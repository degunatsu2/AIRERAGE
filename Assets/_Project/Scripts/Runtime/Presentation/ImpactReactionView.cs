using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 当たった場所の反応（V-10。docs/23 T10-16）。見た目だけで、状態を読むだけ（シミュレーションには影響しない）。
    /// - のけぞりで地形に勢いよくぶつかって跳ね返った（CombatState.BounceCount が増えた）とき: ぶつかった面の手前の面（地形の箱の
    ///   手前の面。足場の縁の光と同じ奥行き）に、ぶつかった所から放射状に広がるひび（中心のつぶれ・放射の割れ目・同心の割れ目と細い枝分かれ。
    ///   ガラスやコンクリートに物が当たったときの割れ方）を入れて数秒で消し、面に沿って広がる土ぼこりと、面から跳ねて重力で落ちるかけらを
    ///   出し、画面を短く揺らす（ScreenShockwaves.Kick。揺れは遊びやすさの設定 A-6 で弱められる。上に描く表示は揺れない）。
    ///   ひびと揺れの大きさは、ぶつかる前の速さで決める。動く足場（地形の箱の外）にぶつかったときは、ひびは入れず土ぼこりだけ。
    /// - 上から水に入った（CombatState.SplashCount が増えた）とき: 水面に、王冠のように外へ飛んで重力で落ちる水滴、速く入ったときは
    ///   遅れて真ん中から立つ水の柱（Worthington jet）、水面に広がる泡の輪、白いしぶきの霧を出す（2026-11-18 に消した星形の
    ///   エフェクトの代わりに、実際の着水の高速度撮影の様子に寄せた）。大きさは入る速さで決める。
    /// 巻き戻しで同じ跳ね返りが 2 回見えることがあるが、見た目だけ。リプレイで遠くへ飛んだ・試合の後のリプレイから戻ったなど、ティックが
    /// 飛んだときは、前の様子を取り直すだけで反応は出さない。
    /// </summary>
    public sealed class ImpactReactionView : MonoBehaviour
    {
        /// <summary>ぶつかった面（キャラクターから見た向き。LeftWall はキャラクターの左にある壁）。</summary>
        public enum Surface
        {
            None,
            Floor,
            Ceiling,
            LeftWall,
            RightWall,
        }

        private const int MaxCracks = 10;
        private const int MaxParticles = 240;
        private const int CrackVariants = 3;
        // ひびの絵の大きさ（ピクセル。下の辺の真ん中から上へ広がる半円）。
        private const int CrackWidth = 192;
        private const int CrackHeight = 96;
        // 地形の箱の手前の面から、ひびとかけらを浮かせる量（m。面と重なってちらつかないように）。
        private const float FaceOffset = 0.04f;
        // 土ぼこり・しぶきを置く奥行き（キャラクターの面より少し手前）。
        private const float DustZ = -0.6f;
        private const float SplashZ = -0.35f;
        // このティック数より大きく飛んだら（リプレイで飛んだなど）、反応を出さずに取り直す。
        private const int MaxTickStep = 12;

        private static readonly Color DustColor = new Color(0.8f, 0.76f, 0.7f, 0.55f);
        private static readonly Color ChipColor = new Color(0.32f, 0.3f, 0.28f, 1f);
        private static readonly Color WaterColor = new Color(0.86f, 0.94f, 1f, 0.92f);
        private static readonly Color FoamColor = new Color(0.94f, 0.98f, 1f, 0.75f);
        private static readonly Color MistColor = new Color(0.95f, 0.98f, 1f, 0.32f);

        [Tooltip("状態を読む相手（SimulationRunner・OnlineRunner など。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("板の見本（SpriteRenderer。絵は起動時に描く。隠しておく）")]
        [SerializeField] private SpriteRenderer _spriteTemplate;
        [Tooltip("ひびを残す秒数（終わりの 0.8 秒で消えていく）")]
        [SerializeField] private float _crackSeconds = 2.6f;
        [Tooltip("ぶつかる前の速さがこの値（m/s）のときに、ひびと揺れが基準の大きさになる")]
        [SerializeField] private float _referenceSpeed = 22f;
        [Tooltip("画面の揺れの強さの倍率（ScreenShockwaves.Kick。0 で揺らさない）")]
        [SerializeField] private float _shake = 1f;
        [Tooltip("ひびを入れる面を探す範囲（m。ぶつかった後のティックで少し離れても見つかるように）")]
        [SerializeField] private float _faceTolerance = 0.9f;

        private ISimulationFeed _feed;
        private ILocalAimSource _local;
        private CharacterState[] _previous = new CharacterState[0];
        private int _lastTick = -1;
        private bool _showingReplay;
        private readonly List<Bounds> _boxes = new List<Bounds>();
        private float _nextBoxScan;
        private readonly List<Crack> _cracks = new List<Crack>();
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly Stack<SpriteRenderer> _pool = new Stack<SpriteRenderer>();
        private readonly Sprite[] _crackSprites = new Sprite[CrackVariants];
        private Sprite _puff;
        private Sprite _glow;
        private Sprite _chip;
        private Sprite _ring;
        private int _serial;

        private sealed class Crack
        {
            public SpriteRenderer Renderer;
            public float Born;
        }

        private sealed class Particle
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Born;
            public float Life;
            public float Size0;
            public float Size1;
            public float Gravity;
            public float Drag;
            public float Spin;
            public float Angle;
            public bool Stretch;
            public float Flatten;
            public float KillBelow;
            public Color Color;
        }

        /// <summary>これまでに入れたひびの数（テスト用）。</summary>
        public int CracksMade { get; private set; }

        /// <summary>今見えているひびの数（テスト用）。</summary>
        public int ActiveCracks => _cracks.Count;

        /// <summary>これまでに出した跳ね返りの反応の数（ひびのない動く足場の分も数える。テスト用）。</summary>
        public int BouncesShown { get; private set; }

        /// <summary>これまでに出した着水のしぶきの数（テスト用）。</summary>
        public int SplashesShown { get; private set; }

        /// <summary>今動いている粒の数（土ぼこり・かけら・水滴・泡・霧。テスト用）。</summary>
        public int ActiveParticles => _particles.Count;

        /// <summary>最後にひびを入れた場所と、向き（面の外向き。テスト用）。</summary>
        public Vector3 LastCrackPoint { get; private set; }

        public Vector2 LastCrackNormal { get; private set; }

        /// <summary>最後に出したしぶきの水面の高さ（テスト用）。</summary>
        public float LastSplashSurface { get; private set; }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _local = _source as ILocalAimSource;
            if (_feed == null || _spriteTemplate == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）か板の見本が設定されていません。当たった場所の反応が出ません", this);
                enabled = false;
                return;
            }
            _spriteTemplate.gameObject.SetActive(false);
            _puff = SoftSprites.CreatePuff(1, "ImpactDust");
            _glow = SoftSprites.CreateGlow("ImpactGlow");
            _chip = CreateChipSprite();
            _ring = CreateRingSprite();
            for (int i = 0; i < CrackVariants; i++)
            {
                _crackSprites[i] = CreateCrackSprite(17 + i * 31);
            }
        }

        private void OnEnable()
        {
            if (_feed != null)
            {
                _feed.Ticked += OnTicked;
            }
        }

        private void OnDisable()
        {
            if (_feed != null)
            {
                _feed.Ticked -= OnTicked;
            }
        }

        private void OnDestroy()
        {
            SoftSprites.Release(_puff);
            SoftSprites.Release(_glow);
            SoftSprites.Release(_chip);
            SoftSprites.Release(_ring);
            foreach (Sprite sprite in _crackSprites)
            {
                SoftSprites.Release(sprite);
            }
        }

        /// <summary>
        /// ぶつかる前と後の速度から、ぶつかった面を決める（跳ね返ると、ぶつかった向きの速度が逆になる。両方なら速かった向き）。
        /// どちらも逆になっていなければ（同じ通知で 2 回跳ねたなど）、速かった向きの面とする。
        /// </summary>
        public static Surface SurfaceOf(Vector2 before, Vector2 now)
        {
            bool flipX = before.x * now.x < 0f;
            bool flipY = before.y * now.y < 0f;
            if (!flipX && !flipY)
            {
                flipX = Mathf.Abs(before.x) > Mathf.Abs(before.y);
                flipY = !flipX;
            }
            if (flipY && (!flipX || Mathf.Abs(before.y) >= Mathf.Abs(before.x)))
            {
                return before.y < 0f ? Surface.Floor : Surface.Ceiling;
            }
            return before.x < 0f ? Surface.LeftWall : Surface.RightWall;
        }

        /// <summary>面の外向き（面からキャラクターの方。Floor なら上）。</summary>
        public static Vector2 NormalOf(Surface surface)
        {
            switch (surface)
            {
                case Surface.Floor: return Vector2.up;
                case Surface.Ceiling: return Vector2.down;
                case Surface.LeftWall: return Vector2.right;
                case Surface.RightWall: return Vector2.left;
                default: return Vector2.zero;
            }
        }

        /// <summary>
        /// ぶつかった所（contact）の面を持つ地形の箱を探す（面までの距離が tolerance 以内で、面の範囲に入っている箱のうちいちばん近いもの）。
        /// </summary>
        public static bool TryFindFace(IReadOnlyList<Bounds> boxes, Surface surface, Vector2 contact, float tolerance, out Bounds box)
        {
            box = default;
            float best = float.MaxValue;
            for (int i = 0; i < boxes.Count; i++)
            {
                Bounds b = boxes[i];
                float distance;
                bool inside;
                switch (surface)
                {
                    case Surface.Floor:
                        distance = Mathf.Abs(b.max.y - contact.y);
                        inside = contact.x >= b.min.x - tolerance && contact.x <= b.max.x + tolerance;
                        break;
                    case Surface.Ceiling:
                        distance = Mathf.Abs(b.min.y - contact.y);
                        inside = contact.x >= b.min.x - tolerance && contact.x <= b.max.x + tolerance;
                        break;
                    case Surface.LeftWall:
                        distance = Mathf.Abs(b.max.x - contact.x);
                        inside = contact.y >= b.min.y - tolerance && contact.y <= b.max.y + tolerance;
                        break;
                    case Surface.RightWall:
                        distance = Mathf.Abs(b.min.x - contact.x);
                        inside = contact.y >= b.min.y - tolerance && contact.y <= b.max.y + tolerance;
                        break;
                    default:
                        return false;
                }
                if (inside && distance <= tolerance && distance < best)
                {
                    best = distance;
                    box = b;
                }
            }
            return best < float.MaxValue;
        }

        private void OnTicked()
        {
            int count = _feed.CharacterCount;
            int tick = _feed.CurrentTick;
            bool jumped = _lastTick >= 0 && (tick < _lastTick - MaxTickStep || tick > _lastTick + MaxTickStep);
            if (_previous.Length != count || jumped || InstantReplay.ShowingOn(_feed) != _showingReplay)
            {
                _showingReplay = InstantReplay.ShowingOn(_feed);
                Resync(count, tick);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState now = _feed.GetState(i);
                CharacterState before = _previous[i];
                if (now.Combat.BounceCount > before.Combat.BounceCount)
                {
                    OnBounce(i, before, now);
                }
                if (now.Combat.SplashCount > before.Combat.SplashCount)
                {
                    OnSplash(i, before, now, tick);
                }
                _previous[i] = now;
            }
            _lastTick = tick;
        }

        private void Resync(int count, int tick)
        {
            _previous = new CharacterState[count];
            for (int i = 0; i < count; i++)
            {
                _previous[i] = _feed.GetState(i);
            }
            _lastTick = tick;
        }

        private void OnBounce(int index, in CharacterState before, in CharacterState now)
        {
            var v0 = new Vector2(before.Velocity.X, before.Velocity.Y);
            var v1 = new Vector2(now.Velocity.X, now.Velocity.Y);
            Surface surface = SurfaceOf(v0, v1);
            Vector2 normal = NormalOf(surface);
            float speed = Mathf.Abs(Vector2.Dot(v0, normal));
            float strength = Mathf.Clamp(speed / Mathf.Max(1f, _referenceSpeed), 0.45f, 1.6f);
            var movement = _feed.GetConfig(index).Movement;
            var center = new Vector2(now.Position.X, now.Position.Y);
            Vector2 contact = center - normal * (surface == Surface.Floor || surface == Surface.Ceiling ? movement.HalfHeight : movement.HalfWidth);
            BouncesShown++;

            EnsureBoxes();
            if (TryFindFace(_boxes, surface, contact, _faceTolerance, out Bounds box))
            {
                // 面の上に乗せ直す（跳ね返った後のティックで少し離れていても、面の上に入れる）。
                contact = SnapToFace(surface, box, contact);
                AddCrack(surface, box, contact, strength);
                SpawnChips(new Vector3(contact.x, contact.y, box.min.z - FaceOffset * 2f), normal, strength);
            }
            SpawnDust(new Vector3(contact.x, contact.y, DustZ), normal, strength);
            if (_shake > 0f)
            {
                // 自分の操作しているキャラクター（と、だれも操作していない画面）は強く、ほかの人は弱く揺らす。
                bool mine = _local == null || _local.TryPeekAim(index, out _);
                ScreenShockwaves.Kick(_shake * strength * (mine ? 1f : 0.55f));
            }
        }

        private static Vector2 SnapToFace(Surface surface, Bounds box, Vector2 contact)
        {
            switch (surface)
            {
                case Surface.Floor: return new Vector2(Mathf.Clamp(contact.x, box.min.x, box.max.x), box.max.y);
                case Surface.Ceiling: return new Vector2(Mathf.Clamp(contact.x, box.min.x, box.max.x), box.min.y);
                case Surface.LeftWall: return new Vector2(box.max.x, Mathf.Clamp(contact.y, box.min.y, box.max.y));
                default: return new Vector2(box.min.x, Mathf.Clamp(contact.y, box.min.y, box.max.y));
            }
        }

        // 手前の面に、ぶつかった所の縁から面の中へ広がるひびを入れる（面からはみ出さない大きさに縮める）。
        private void AddCrack(Surface surface, Bounds box, Vector2 contact, float strength)
        {
            bool horizontal = surface == Surface.Floor || surface == Surface.Ceiling;
            float along = horizontal ? box.size.x : box.size.y;
            float depth = horizontal ? box.size.y : box.size.x;
            float radius = Mathf.Min(0.55f + 0.55f * strength, along * 0.5f, depth);
            if (radius < 0.2f)
            {
                return;
            }
            // 面の縁に沿って、ひびが面の端からはみ出さない所へずらす。
            if (horizontal)
            {
                contact.x = Mathf.Clamp(contact.x, box.min.x + radius, box.max.x - radius);
            }
            else
            {
                contact.y = Mathf.Clamp(contact.y, box.min.y + radius, box.max.y - radius);
            }
            if (_cracks.Count >= MaxCracks)
            {
                Release(_cracks[0].Renderer);
                _cracks.RemoveAt(0);
            }
            SpriteRenderer renderer = Take();
            renderer.sprite = _crackSprites[_serial++ % CrackVariants];
            renderer.color = Color.white;
            renderer.sortingOrder = 30;
            Transform t = renderer.transform;
            t.position = new Vector3(contact.x, contact.y, box.min.z - FaceOffset);
            // 絵の上（ひびが広がる向き）を、面の中（外向きの逆）へ。
            Vector2 inward = -NormalOf(surface);
            float angle = Mathf.Atan2(-inward.x, inward.y) * Mathf.Rad2Deg;
            // 同じ形ばかりに見えないように、左右を時々反転する。
            float flip = (_serial & 1) == 0 ? 1f : -1f;
            t.rotation = Quaternion.Euler(0f, 0f, angle);
            t.localScale = new Vector3(radius * flip, radius, 1f);
            _cracks.Add(new Crack { Renderer = renderer, Born = Time.time });
            CracksMade++;
            LastCrackPoint = t.position;
            LastCrackNormal = NormalOf(surface);
        }

        // 面に沿って両側へ広がる土ぼこり。
        private void SpawnDust(Vector3 at, Vector2 normal, float strength)
        {
            var tangent = new Vector3(normal.y, -normal.x, 0f);
            var n = new Vector3(normal.x, normal.y, 0f);
            int count = Mathf.RoundToInt(7 + 6 * strength);
            for (int k = 0; k < count; k++)
            {
                float side = k % 2 == 0 ? 1f : -1f;
                float spread = Random.Range(1.6f, 5.5f) * Mathf.Sqrt(strength);
                Particle p = Spawn(_puff, at + n * Random.Range(0.05f, 0.25f) + tangent * side * Random.Range(0f, 0.25f), DustColor, 0);
                if (p == null)
                {
                    return;
                }
                p.Velocity = tangent * side * spread + n * Random.Range(0.4f, 2.2f) * strength;
                p.Life = Random.Range(0.55f, 1.05f);
                p.Size0 = Random.Range(0.25f, 0.45f) * strength;
                p.Size1 = p.Size0 * Random.Range(2.4f, 3.4f);
                p.Drag = 3.2f;
                p.Gravity = -0.6f;
                p.Spin = Random.Range(-90f, 90f);
            }
        }

        // 面から跳ねて、重力で落ちるかけら。
        private void SpawnChips(Vector3 at, Vector2 normal, float strength)
        {
            var tangent = new Vector3(normal.y, -normal.x, 0f);
            var n = new Vector3(normal.x, normal.y, 0f);
            int count = Mathf.RoundToInt(4 + 4 * strength);
            for (int k = 0; k < count; k++)
            {
                Particle p = Spawn(_chip, at, ChipColor, 32);
                if (p == null)
                {
                    return;
                }
                p.Velocity = n * Random.Range(2.5f, 7f) * strength + tangent * Random.Range(-4f, 4f) * strength;
                p.Life = Random.Range(0.5f, 0.85f);
                p.Size0 = p.Size1 = Random.Range(0.06f, 0.15f);
                p.Gravity = 22f;
                p.Spin = Random.Range(-720f, 720f);
                p.Angle = Random.Range(0f, 360f);
            }
        }

        private void OnSplash(int index, in CharacterState before, in CharacterState now, int tick)
        {
            float entry = Mathf.Abs(Mathf.Min(before.Velocity.Y, now.Velocity.Y));
            float k = Mathf.Clamp(entry / 18f, 0.35f, 1.5f);
            float surface = now.Position.Y;
            IReadOnlyList<StageZone> zones = _feed.ActiveZones ?? _feed.Zones;
            MatchRules rules = _feed.Rules;
            if (zones != null && StageZones.FindWater(now.Position, zones, tick, rules != null ? rules.Seed : 0, out StageZone water))
            {
                surface = water.MaxY;
            }
            SplashesShown++;
            LastSplashSurface = surface;
            var at = new Vector3(now.Position.X, surface, SplashZ);

            // 王冠のように外へ飛ぶ水滴（速さの向きに伸ばす）。
            int crown = Mathf.RoundToInt(10 + 10 * k);
            for (int i = 0; i < crown; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                Particle p = Spawn(_glow, at + new Vector3(side * Random.Range(0.05f, 0.35f), 0.05f, Random.Range(-0.1f, 0.1f)), WaterColor, 33);
                if (p == null)
                {
                    return;
                }
                p.Velocity = new Vector3(side * Random.Range(1.2f, 4.6f) * k, Random.Range(3f, 7.5f) * k, 0f);
                p.Life = Random.Range(0.55f, 0.95f);
                p.Size0 = p.Size1 = Random.Range(0.08f, 0.17f);
                p.Gravity = 16f;
                p.Stretch = true;
                p.KillBelow = surface - 0.05f;
            }
            // 速く入ったときは、遅れて真ん中から立つ水の柱（落ちた物の後にできたくぼみが戻るときに立つ）。
            if (k >= 0.7f)
            {
                for (int i = 0; i < 6; i++)
                {
                    Particle p = Spawn(_glow, at + new Vector3(Random.Range(-0.06f, 0.06f), 0f, 0f), WaterColor, 33);
                    if (p == null)
                    {
                        return;
                    }
                    p.Born += 0.12f + i * 0.025f;
                    p.Velocity = new Vector3(Random.Range(-0.4f, 0.4f), (5.5f + i * 0.7f) * Mathf.Min(k, 1.2f), 0f);
                    p.Life = 0.75f;
                    p.Size0 = p.Size1 = 0.2f - i * 0.018f;
                    p.Gravity = 16f;
                    p.Stretch = true;
                    p.KillBelow = surface - 0.05f;
                }
            }
            // 水面に広がる泡の輪（少し上から見た楕円）。
            Particle ring = Spawn(_ring, at + new Vector3(0f, 0.02f, 0f), FoamColor, 31);
            if (ring != null)
            {
                ring.Life = 0.9f;
                ring.Size0 = 0.5f * k;
                ring.Size1 = 2.6f * k;
                ring.Flatten = 0.22f;
            }
            // 白いしぶきの霧。
            for (int i = 0; i < 5; i++)
            {
                Particle p = Spawn(_puff, at + new Vector3(Random.Range(-0.4f, 0.4f) * k, Random.Range(0.1f, 0.4f), 0f), MistColor, 30);
                if (p == null)
                {
                    return;
                }
                p.Velocity = new Vector3(Random.Range(-1.2f, 1.2f) * k, Random.Range(0.4f, 1.4f), 0f);
                p.Life = Random.Range(0.8f, 1.2f);
                p.Size0 = 0.4f * k;
                p.Size1 = 1.6f * k;
                p.Drag = 2.2f;
                p.Spin = Random.Range(-60f, 60f);
            }
        }

        private Particle Spawn(Sprite sprite, Vector3 position, Color color, int order)
        {
            if (_particles.Count >= MaxParticles)
            {
                return null;
            }
            SpriteRenderer renderer = Take();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            var p = new Particle
            {
                Renderer = renderer,
                Position = position,
                Born = Time.time,
                Life = 1f,
                Size0 = 0.2f,
                Size1 = 0.2f,
                Color = color,
                KillBelow = float.NegativeInfinity,
            };
            renderer.enabled = false;
            _particles.Add(p);
            return p;
        }

        private void Update()
        {
            float now = Time.time;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = _cracks.Count - 1; i >= 0; i--)
            {
                Crack crack = _cracks[i];
                float age = now - crack.Born;
                if (age >= _crackSeconds)
                {
                    Release(crack.Renderer);
                    _cracks.RemoveAt(i);
                    continue;
                }
                float fade = Mathf.Clamp01((_crackSeconds - age) / 0.8f);
                // 入った瞬間は少し濃く、その後は割れ目の濃さのまま。
                float alpha = fade * (age < 0.08f ? 1f : 0.9f);
                crack.Renderer.color = new Color(1f, 1f, 1f, alpha);
            }
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                float age = now - p.Born;
                if (age < 0f)
                {
                    continue;
                }
                float k = age / p.Life;
                if (k >= 1f || p.Position.y < p.KillBelow)
                {
                    Release(p.Renderer);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.Velocity.y -= p.Gravity * dt;
                p.Velocity *= Mathf.Exp(-p.Drag * dt);
                p.Position += p.Velocity * dt;
                p.Angle += p.Spin * dt;
                float size = Mathf.Lerp(p.Size0, p.Size1, 1f - (1f - k) * (1f - k));
                Transform t = p.Renderer.transform;
                t.position = p.Position;
                if (p.Stretch)
                {
                    // 水滴は速さの向きに伸ばす。
                    float speed = p.Velocity.magnitude;
                    float angle = Mathf.Atan2(p.Velocity.y, p.Velocity.x) * Mathf.Rad2Deg - 90f;
                    t.rotation = Quaternion.Euler(0f, 0f, angle);
                    t.localScale = new Vector3(size, size * (1f + speed * 0.09f), 1f);
                }
                else
                {
                    t.rotation = Quaternion.Euler(0f, 0f, p.Angle);
                    t.localScale = new Vector3(size, p.Flatten > 0f ? size * p.Flatten : size, 1f);
                }
                Color c = p.Color;
                // 出てすぐに濃くなり、終わりへ消えていく。
                c.a *= Mathf.Clamp01(age / 0.05f) * (1f - k * k);
                p.Renderer.color = c;
                p.Renderer.enabled = true;
            }
        }

        // 地形の箱（SceneTerrainBuilder と同じ条件。層 0 の回転していない BoxCollider で Z = 0 を横切るもの）を集め直す。
        // ステージのシーンは試合より前に読み込まれる。見つからなければ 1 秒ごとに探し直す。
        private void EnsureBoxes()
        {
            if (_boxes.Count > 0 || Time.unscaledTime < _nextBoxScan)
            {
                return;
            }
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

        /// <summary>地形の箱を集め直す（テスト用。ステージを差し替えたとき）。</summary>
        public void RescanTerrain()
        {
            _boxes.Clear();
            _nextBoxScan = 0f;
        }

        private SpriteRenderer Take()
        {
            SpriteRenderer renderer = _pool.Count > 0 ? _pool.Pop() : Instantiate(_spriteTemplate, transform);
            renderer.gameObject.SetActive(true);
            renderer.enabled = true;
            return renderer;
        }

        private void Release(SpriteRenderer renderer)
        {
            renderer.gameObject.SetActive(false);
            _pool.Push(renderer);
        }

        // ひびの絵: 下の辺の真ん中（ぶつかった所）から上へ広がる半円。中心のつぶれ、放射の割れ目（ゆらいで細くなる）と細い枝、
        // 放射の割れ目をつなぐ同心の割れ目。色は黒に近い灰色で、割れ目の下側に薄い明るい縁（欠けた面に当たる光）。
        private static Sprite CreateCrackSprite(int seed)
        {
            var rng = new System.Random(seed);
            var segments = new List<Vector4>();
            var widths = new List<float>();
            var origin = new Vector2(CrackWidth * 0.5f, 0f);
            float reach = CrackHeight * 0.96f;
            int rays = 7 + rng.Next(3);
            var rayPoints = new List<List<Vector2>>();
            for (int r = 0; r < rays; r++)
            {
                float angle = Mathf.Lerp(12f, 168f, (r + 0.5f + (float)(rng.NextDouble() - 0.5) * 0.6f) / rays) * Mathf.Deg2Rad;
                float length = reach * (0.55f + 0.45f * (float)rng.NextDouble());
                var points = new List<Vector2> { origin };
                Vector2 p = origin;
                int steps = 6;
                for (int s = 1; s <= steps; s++)
                {
                    angle += (float)(rng.NextDouble() - 0.5) * 0.45f;
                    float step = length / steps;
                    var next = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
                    float w = Mathf.Lerp(2.8f, 0.7f, (float)s / steps);
                    segments.Add(new Vector4(p.x, p.y, next.x, next.y));
                    widths.Add(w);
                    points.Add(next);
                    // 細い枝。
                    if (s >= 2 && s < steps && rng.NextDouble() < 0.4)
                    {
                        float branch = angle + (rng.NextDouble() < 0.5 ? -1f : 1f) * (0.4f + 0.5f * (float)rng.NextDouble());
                        var end = next + new Vector2(Mathf.Cos(branch), Mathf.Sin(branch)) * step * (1f + (float)rng.NextDouble());
                        segments.Add(new Vector4(next.x, next.y, end.x, end.y));
                        widths.Add(w * 0.6f);
                    }
                    p = next;
                }
                rayPoints.Add(points);
            }
            // 同心の割れ目（となりの放射の割れ目の、同じくらいの距離の点どうしをつなぐ。全部はつながない）。
            for (int ring = 1; ring <= 2; ring++)
            {
                for (int r = 0; r + 1 < rayPoints.Count; r++)
                {
                    if (rng.NextDouble() < 0.35)
                    {
                        continue;
                    }
                    int at = ring * 2;
                    List<Vector2> a = rayPoints[r];
                    List<Vector2> b = rayPoints[r + 1];
                    if (at < a.Count && at < b.Count)
                    {
                        Vector2 mid = (a[at] + b[at]) * 0.5f + (a[at] + b[at] - 2f * origin).normalized * 3f;
                        segments.Add(new Vector4(a[at].x, a[at].y, mid.x, mid.y));
                        segments.Add(new Vector4(mid.x, mid.y, b[at].x, b[at].y));
                        widths.Add(1.1f);
                        widths.Add(1.1f);
                    }
                }
            }
            var texture = new Texture2D(CrackWidth, CrackHeight, TextureFormat.RGBA32, false)
            {
                name = "ImpactCrack" + seed,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[CrackWidth * CrackHeight];
            for (int y = 0; y < CrackHeight; y++)
            {
                for (int x = 0; x < CrackWidth; x++)
                {
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    float dark = 0f;
                    float light = 0f;
                    for (int s = 0; s < segments.Count; s++)
                    {
                        Vector4 seg = segments[s];
                        // 遠い割れ目は飛ばす（囲む箱の外）。
                        float pad = widths[s] + 3f;
                        if (q.x < Mathf.Min(seg.x, seg.z) - pad || q.x > Mathf.Max(seg.x, seg.z) + pad
                            || q.y < Mathf.Min(seg.y, seg.w) - pad || q.y > Mathf.Max(seg.y, seg.w) + pad)
                        {
                            continue;
                        }
                        float d = DistanceToSegment(q, new Vector2(seg.x, seg.y), new Vector2(seg.z, seg.w));
                        dark = Mathf.Max(dark, Mathf.Clamp01(widths[s] * 0.5f + 0.6f - d));
                        // 割れ目の少し下に、薄い明るい縁。
                        float dl = DistanceToSegment(q + new Vector2(0f, 1.6f), new Vector2(seg.x, seg.y), new Vector2(seg.z, seg.w));
                        light = Mathf.Max(light, Mathf.Clamp01(widths[s] * 0.4f + 0.5f - dl));
                    }
                    // 中心のつぶれ（ぶつかった所は細かく砕けて暗い）。
                    float r0 = Vector2.Distance(q, origin);
                    float crush = Mathf.Clamp01(1f - r0 / 11f) * (0.55f + 0.45f * Mathf.PerlinNoise(x * 0.35f + seed, y * 0.35f));
                    // ぶつかった所の周りの薄いすす（面が少し暗くなる）。
                    float scuff = Mathf.Clamp01(1f - r0 / (CrackHeight * 0.75f));
                    float a = Mathf.Max(Mathf.Max(dark, crush), scuff * scuff * 0.22f);
                    float shade = Mathf.Lerp(0.05f, 0.12f, 1f - dark);
                    if (light > dark)
                    {
                        // 明るい縁は、割れ目に重ならない所だけ。
                        float l = (light - dark) * 0.35f;
                        pixels[y * CrackWidth + x] = new Color(1f, 1f, 1f, Mathf.Max(a * 0.6f, l));
                    }
                    else
                    {
                        pixels[y * CrackWidth + x] = new Color(shade, shade * 0.97f, shade * 0.94f, a);
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            // 下の辺の真ん中が中心。絵の幅が 2（半径 1）になる大きさ。
            return Sprite.Create(texture, new Rect(0f, 0f, CrackWidth, CrackHeight), new Vector2(0.5f, 0f), CrackWidth * 0.5f);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        // かけら: 角の少し欠けた小さな多角形（明るさに少しむら）。
        private static Sprite CreateChipSprite()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ImpactChip",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    // 斜めに切った 5 角形（半平面の重なり）。
                    float d = Mathf.Max(Mathf.Max(Mathf.Abs(u) * 0.95f, Mathf.Abs(v)), (u + v) * 0.62f + 0.2f);
                    float alpha = Mathf.Clamp01((0.85f - d) * 12f);
                    float shade = 0.75f + 0.25f * (v * 0.5f + 0.5f);
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        // 泡の輪: 内側が透ける白い輪（ふちにむら）。
        private static Sprite CreateRingSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ImpactFoamRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float noise = Mathf.PerlinNoise(Mathf.Atan2(v, u) * 2.5f + 4f, r * 6f);
                    float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / (0.1f + 0.08f * noise));
                    float inner = Mathf.Clamp01(1f - r) * 0.18f;
                    float alpha = Mathf.Max(band * band * (0.6f + 0.4f * noise), inner) * (r < 1f ? 1f : 0f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
        }
    }
}
