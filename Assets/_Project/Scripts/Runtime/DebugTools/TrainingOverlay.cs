using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.Presentation;
using UnityEngine;

namespace Airerage.Runtime.DebugTools
{
    /// <summary>
    /// トレーニングの表示（A-3。docs/23 6.18）。シミュレーションを読むだけで、何も書き込まない。
    /// 判定の表示: 体の当たり（やられ判定。黄色、無敵の間は緑、ガード中は水色）・出ている攻撃の判定すべて（赤）・技で置いた物（オレンジ）。
    /// 吹き飛びの予測: 吹き飛んだ人ごとに、何も入力しない場合の軌道の線（白。撃破になるなら赤と KO の印）。次に吹き飛ぶまで残す。
    /// どちらもトレーニングの設定（PlayerPrefs）で ON/OFF。初めは OFF。
    /// </summary>
    public sealed class TrainingOverlay : MonoBehaviour
    {
        private const string TrajectoryKey = "Airerage.Training.Trajectory";
        private const string HitboxesKey = "Airerage.Training.Hitboxes";
        private const float HitboxZ = -0.7f; // キャラクターと攻撃の判定の線（-0.6）の手前
        private const float TrajectoryZ = -0.5f;
        private const float LineWidth = 0.06f;

        private static readonly Color HurtColor = new Color(1f, 0.9f, 0.2f, 0.9f);
        private static readonly Color UntouchableColor = new Color(0.35f, 1f, 0.45f, 0.9f);
        private static readonly Color GuardColor = new Color(0.3f, 0.85f, 1f, 0.95f);
        private static readonly Color AttackColor = new Color(1f, 0.2f, 0.2f, 0.95f);
        private static readonly Color PlacedColor = new Color(1f, 0.6f, 0.15f, 0.9f);
        private static readonly Color PathColor = new Color(1f, 1f, 1f, 0.85f);
        private static readonly Color KoPathColor = new Color(1f, 0.25f, 0.25f, 0.95f);

        [SerializeField] private MonoBehaviour _source;
        [SerializeField] private Material _lineMaterial;

        private readonly List<LineRenderer> _boxes = new List<LineRenderer>();
        private readonly Dictionary<int, LineRenderer> _paths = new Dictionary<int, LineRenderer>();
        private readonly Dictionary<int, bool> _knockouts = new Dictionary<int, bool>();
        private ISimulationFeed _feed;
        private int _boxesUsed;
        private bool _trajectory;
        private bool _hitboxes;
        private GUIStyle _koStyle;
        private Camera _camera;

        /// <summary>吹き飛びの予測を出すか。</summary>
        public bool TrajectoryEnabled
        {
            get => _trajectory;
            set
            {
                _trajectory = value;
                PlayerPrefs.SetInt(TrajectoryKey, value ? 1 : 0);
                PlayerPrefs.Save();
                if (!value)
                {
                    ClearTrajectories();
                }
            }
        }

        /// <summary>判定を出すか。</summary>
        public bool HitboxesEnabled
        {
            get => _hitboxes;
            set
            {
                _hitboxes = value;
                PlayerPrefs.SetInt(HitboxesKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>描いた判定の線の数（テスト用）。</summary>
        public int BoxCount => _boxesUsed;

        /// <summary>吹き飛びの予測の線がある人の数（テスト用）。</summary>
        public int TrajectoryCount => _paths.Count;

        /// <summary>index の予測の線（テスト用。なければ null）。</summary>
        public LineRenderer TrajectoryOf(int index) => _paths.TryGetValue(index, out LineRenderer line) ? line : null;

        /// <summary>index の予測が撃破で終わるか（テスト用）。</summary>
        public bool TrajectoryKnocksOut(int index) => _knockouts.TryGetValue(index, out bool ko) && ko;

        /// <summary>組み立て（ビルダーとテスト用）。</summary>
        public void Configure(MonoBehaviour source, Material lineMaterial)
        {
            _source = source;
            _lineMaterial = lineMaterial;
            _feed = source as ISimulationFeed;
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _trajectory = PlayerPrefs.GetInt(TrajectoryKey, 0) != 0;
            _hitboxes = PlayerPrefs.GetInt(HitboxesKey, 0) != 0;
        }

        /// <summary>予測の線を全部消す（状態の読み込み・位置のリセットのとき）。</summary>
        public void ClearTrajectories()
        {
            foreach (LineRenderer line in _paths.Values)
            {
                if (line != null)
                {
                    Destroy(line.gameObject);
                }
            }
            _paths.Clear();
            _knockouts.Clear();
        }

        /// <summary>index の予測の線を置き換える。</summary>
        public void SetTrajectory(int index, List<System.Numerics.Vector2> path, bool knockedOut)
        {
            if (!_trajectory || path == null || path.Count < 2)
            {
                return;
            }
            if (!_paths.TryGetValue(index, out LineRenderer line) || line == null)
            {
                line = CreateLine($"Trajectory {index}", false);
                _paths[index] = line;
            }
            line.positionCount = path.Count;
            for (int i = 0; i < path.Count; i++)
            {
                line.SetPosition(i, new Vector3(path[i].X, path[i].Y, TrajectoryZ));
            }
            Color color = knockedOut ? KoPathColor : PathColor;
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, 0.25f);
            line.enabled = true;
            _knockouts[index] = knockedOut;
        }

        private void LateUpdate()
        {
            _boxesUsed = 0;
            if (_hitboxes && _feed != null && _feed.CharacterCount > 0)
            {
                DrawHitboxes();
            }
            for (int i = _boxesUsed; i < _boxes.Count; i++)
            {
                _boxes[i].enabled = false;
            }
        }

        private void DrawHitboxes()
        {
            int count = _feed.CharacterCount;
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                CharacterConfig config = _feed.GetConfig(i);
                DrawCharacter(state, config);
                if (_feed.TryGetClone(i, out CharacterState clone))
                {
                    DrawCharacter(clone, config);
                }
            }
            WorldObjects objects = _feed.Objects;
            if (objects == null)
            {
                return;
            }
            for (int i = 0; i < objects.Count; i++)
            {
                WorldObject item = objects[i];
                if (item.Ended || item.Owner < 0 || item.Owner >= count)
                {
                    continue;
                }
                if (PlacementRules.TryGetHalfExtents(item, _feed.GetConfig(item.Owner), out System.Numerics.Vector2 half))
                {
                    DrawBox(item.Position, half, 0f, PlacedColor);
                }
            }
        }

        private void DrawCharacter(in CharacterState state, CharacterConfig config)
        {
            if (state.Combat.IsWaitingToRespawn || state.Combat.IsAway)
            {
                return;
            }
            var half = new System.Numerics.Vector2(config.Movement.HalfWidth, config.Movement.HalfHeight);
            var center = new System.Numerics.Vector2(state.Position.X, state.Position.Y);
            Color hurt = state.Combat.IsUntouchable ? UntouchableColor : state.Action.Kind == ActionKind.Guard ? GuardColor : HurtColor;
            DrawBox(center, half, 0f, hurt);
            if (state.Action.Kind != ActionKind.Attack)
            {
                return;
            }
            AttackData attack = config.Combat.Get(state.Action.Attack);
            foreach (AttackHit hit in attack.Hits)
            {
                if (!hit.IsActiveAt(state.Action.Ticks) || !attack.Uses(hit.Charge, state.Action.Charge))
                {
                    continue;
                }
                HitResolver.Hitbox(state, hit, out System.Numerics.Vector2 hitCenter, out System.Numerics.Vector2 hitHalf);
                DrawBox(hitCenter, hitHalf, HitResolver.HitAngle(state, hit), AttackColor);
            }
        }

        private void DrawBox(System.Numerics.Vector2 center, System.Numerics.Vector2 half, float angle, Color color)
        {
            if (_boxesUsed == _boxes.Count)
            {
                _boxes.Add(CreateLine($"Box {_boxes.Count}", true));
            }
            LineRenderer line = _boxes[_boxesUsed++];
            line.enabled = true;
            line.startColor = color;
            line.endColor = color;
            for (int i = 0; i < 4; i++)
            {
                System.Numerics.Vector2 corner = HitShapes.Corner(center, half, angle, i);
                line.SetPosition(i, new Vector3(corner.X, corner.Y, HitboxZ));
            }
        }

        private LineRenderer CreateLine(string name, bool box)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _lineMaterial;
            line.useWorldSpace = true;
            line.loop = box;
            line.positionCount = box ? 4 : 0;
            line.widthMultiplier = box ? LineWidth : LineWidth * 1.4f;
            line.numCornerVertices = box ? 0 : 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void OnGUI()
        {
            if (_knockouts.Count == 0 || !HudFade.Revealed)
            {
                return;
            }
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            if (_camera == null)
            {
                return;
            }
            _koStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = KoPathColor } };
            foreach (KeyValuePair<int, bool> pair in _knockouts)
            {
                if (!pair.Value || !_paths.TryGetValue(pair.Key, out LineRenderer line) || line == null || line.positionCount == 0)
                {
                    continue;
                }
                Vector3 end = line.GetPosition(line.positionCount - 1);
                Vector3 screen = _camera.WorldToScreenPoint(end);
                if (screen.z <= 0f)
                {
                    continue;
                }
                GameFonts.Label(new Rect(screen.x - 30f, Screen.height - screen.y - 28f, 60f, 24f), "KO", _koStyle);
            }
        }
    }
}
