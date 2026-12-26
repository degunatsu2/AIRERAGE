using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の画面の縁の演出（docs/23 T10-16）。見た目と音だけで、状態を読むだけ（シミュレーションには影響しない）。
    /// - V-8 撃破の線が近い: この PC で操作しているキャラクター（CPU と観戦は除く）が撃破の線（StageBounds）に近いか、このままの速さで
    ///   _dangerLookAhead 秒以内に越えそうなら、その側の画面の縁を赤いグラデーションで染める（近いほど濃く太く。とても危ないときは脈打つ）。
    ///   どちらの側が危ないかが画面の向きで分かる（スマブラの撃破の線は見えないので、近づいたことを画面の縁で知らせる。レースゲームの
    ///   ぶつかりそうな向きの縁の表示と同じ考え）。脈打つ強さは遊びやすさの光の設定（A-6 の FLASH）で弱められる。
    /// - V-9 速さ: この PC で操作している人が 1 人だけのとき（トレーニング・シングル・ネットワーク対戦）、速さが _speedLow から _speedHigh
    ///   （m/s）へ上がるほど、キャラクターの周りに進む向きと平行な細い光の線が後ろへ流れ（メニューのスカイダイブの速さの線と同じ、
    ///   真ん中が明るく両端が消える線）、耳もとを切る風の音（SoundId.SpeedWind。継ぎ目なく繰り返す）が大きく高くなる。線の数と明るさは
    ///   遊びやすさの揺れの設定（A-6 の SHAKE）を掛ける（0 なら出さない）。ローカル対戦で何人も操作しているときは出さない（だれの速さか
    ///   分からないので）。
    /// - 撃破の瞬間: ステージの外へ出た所の画面の端に、図形の演出を出す（BattleActs。FATAL の瞬間の平らな絵と、復帰の光の柱も。docs/15 6.80）。
    /// 試合中（Playing・アディショナルタイム。ルールのないトレーニングはいつも）だけ出す。試合の後のリプレイ（InstantReplay）の間と、
    /// 一時停止（ティックが止まった）の間は、縁と線を消し、風の音を小さくして止める。表示の上には描かない（GUI.depth）。
    /// </summary>
    public sealed class MatchScreenFx : MonoBehaviour
    {
        /// <summary>画面の縁（撃破の線の向き）。</summary>
        public enum Side
        {
            Left = 0,
            Right = 1,
            Bottom = 2,
            Top = 3,
        }

        /// <summary>ほかの表示より奥に描く深さ（ほかの HUD は 0、必殺技の暗転は 1）。</summary>
        public const int Depth = 2;

        private const int SideCount = 4;
        private const int MaxLines = 48;
        // ティックがこの秒数より長く止まったら、一時停止とみなす。
        private const float StallSeconds = 0.25f;

        [Tooltip("状態を読む相手（SimulationRunner・LocalMatchRunner・OnlineRunner。ISimulationFeed と ILocalAimSource）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("キャラクターの位置と進む向きを画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("風の音の音源と音量（GameAudio）")]
        [SerializeField] private GameAudio _audio;
        [Header("V-8 撃破の線")]
        [Tooltip("撃破の線からこの距離（m）より近づくと、縁が染まり始める")]
        [SerializeField] private float _dangerRange = 9f;
        [Tooltip("このままの速さで、この秒数以内に撃破の線を越えそうなら染める")]
        [SerializeField] private float _dangerLookAhead = 0.7f;
        [SerializeField] private Color _dangerColor = new Color(1f, 0.16f, 0.1f);
        [Tooltip("いちばん危ないときの縁の太さ（画面の高さに対する割合）")]
        [SerializeField] private float _dangerThickness = 0.2f;
        [Header("V-9 速さ")]
        [Tooltip("この速さ（m/s）から線と風の音が出始める（前の速さの上限の落下 20・ワイヤー 22 m/s より少し上）")]
        [SerializeField] private float _speedLow = 24f;
        [Tooltip("この速さ（m/s）で線と風の音がいちばん強くなる（速さの上限は 40 m/s）")]
        [SerializeField] private float _speedHigh = 36f;
        [Tooltip("いちばん速いときに 1 秒に出す線の数")]
        [SerializeField] private float _linesPerSecond = 70f;
        [Tooltip("線が流れて消えるまでの秒数")]
        [SerializeField] private float _lineSeconds = 0.24f;
        [Tooltip("いちばん速いときの風の音の大きさ（効果音の音量を掛ける）")]
        [SerializeField] private float _windVolume = 0.5f;

        private ISimulationFeed _feed;
        private ILocalAimSource _local;
        private readonly float[] _danger = new float[SideCount];
        private readonly float[] _target = new float[SideCount];
        private readonly List<Line> _lines = new List<Line>();
        private float _speed01;
        private float _spawnCarry;
        private int _lastTick = -1;
        private float _tickChangedAt;
        private Texture2D _edgeH;
        private Texture2D _edgeV;
        private Texture2D _streak;
        private AudioSource _wind;
        private Vector2 _focus;
        private Vector2 _flow;
        private BattleActs _battle;

        private struct Line
        {
            public Vector2 Center;
            public Vector2 Velocity;
            public float Angle;
            public float Length;
            public float Width;
            public float Born;
            public float Strength;
        }

        /// <summary>縁の側 side の今の危なさ（0〜1。なめらかにしたもの。テスト用）。</summary>
        public float DangerOf(Side side)
        {
            return _danger[(int)side];
        }

        /// <summary>撃破の瞬間の演出（テスト用）。</summary>
        public BattleActs Battle => _battle;

        /// <summary>今の速さの強さ（0〜1。なめらかにしたもの。テスト用）。</summary>
        public float Speed01 => _speed01;

        /// <summary>今流れている速さの線の数（テスト用）。</summary>
        public int ActiveLines => _lines.Count;

        /// <summary>これまでに出した速さの線の数（テスト用）。</summary>
        public int LinesSpawned { get; private set; }

        /// <summary>風の音の今の大きさ（鳴っていなければ 0。テスト用）。</summary>
        public float WindVolume => _wind != null && _wind.isPlaying ? _wind.volume : 0f;

        /// <summary>
        /// 撃破の線までの距離 distance（m。越えていれば 0）と、線へ近づく速さ approachSpeed（m/s。離れていれば 0 以下）から、危なさ（0〜1）を
        /// 求める: 近いほど大きく（range で 0）、このままの速さで lookAhead 秒以内に越えそうなら、その早さに応じて大きくする。
        /// </summary>
        public static float Danger(float distance, float approachSpeed, float range, float lookAhead)
        {
            distance = Mathf.Max(0f, distance);
            float near = 1f - Mathf.SmoothStep(0f, 1f, distance / Mathf.Max(0.01f, range));
            float soon = 0f;
            if (approachSpeed > 0.1f && lookAhead > 0f)
            {
                float time = distance / approachSpeed;
                soon = time < lookAhead ? (1f - time / lookAhead) * 0.9f : 0f;
            }
            return Mathf.Clamp01(Mathf.Max(near, soon));
        }

        /// <summary>キャラクターの位置と速度から、縁の側 side の危なさを求める（Danger）。</summary>
        public static float DangerAt(Side side, Vector2 position, Vector2 velocity, StageBounds bounds, float range, float lookAhead)
        {
            switch (side)
            {
                case Side.Left: return Danger(position.x - bounds.MinX, -velocity.x, range, lookAhead);
                case Side.Right: return Danger(bounds.MaxX - position.x, velocity.x, range, lookAhead);
                case Side.Bottom: return Danger(position.y - bounds.MinY, -velocity.y, range, lookAhead);
                default: return Danger(bounds.MaxY - position.y, velocity.y, range, lookAhead);
            }
        }

        /// <summary>速さ（m/s）から、線と風の強さ（0〜1）を求める。</summary>
        public static float SpeedStrength(float speed, float low, float high)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(low, high, speed));
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _local = _source as ILocalAimSource;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません。画面の縁の演出が出ません", this);
                enabled = false;
                return;
            }
            _edgeH = CreateEdge(64, 1, horizontal: true);
            _edgeV = CreateEdge(1, 64, horizontal: false);
            _streak = CreateStreak();
            _battle = new BattleActs(this, _feed, _local, _audio != null ? _audio : FindFirstObjectByType<GameAudio>());
            _wind = gameObject.AddComponent<AudioSource>();
            _wind.loop = true;
            _wind.playOnAwake = false;
            _wind.spatialBlend = 0f;
            _wind.volume = 0f;
        }

        private void OnDestroy()
        {
            Destroy(_edgeH);
            Destroy(_edgeV);
            Destroy(_streak);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            int tick = _feed.CurrentTick;
            if (tick != _lastTick)
            {
                _lastTick = tick;
                _tickChangedAt = now;
            }
            bool active = IsActive() && now - _tickChangedAt < StallSeconds;

            // V-8: 操作している人ごとに各側の危なさを求め、いちばん危ない値を使う。
            float[] target = _target;
            System.Array.Clear(target, 0, SideCount);
            int locals = 0;
            int single = -1;
            if (active && _local != null)
            {
                StageBounds? bounds = _local.Bounds;
                int count = _feed.CharacterCount;
                for (int i = 0; i < count; i++)
                {
                    if (!_local.TryPeekAim(i, out _))
                    {
                        continue;
                    }
                    CharacterState state = _feed.GetState(i);
                    if (state.Combat.IsWaitingToRespawn || state.Combat.IsAway)
                    {
                        continue;
                    }
                    locals++;
                    single = i;
                    if (bounds.HasValue)
                    {
                        var position = new Vector2(state.Position.X, state.Position.Y);
                        var velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
                        for (int s = 0; s < SideCount; s++)
                        {
                            target[s] = Mathf.Max(target[s], DangerAt((Side)s, position, velocity, bounds.Value, _dangerRange, _dangerLookAhead));
                        }
                    }
                }
            }
            for (int s = 0; s < SideCount; s++)
            {
                float rate = target[s] > _danger[s] ? 10f : 3f;
                _danger[s] = Mathf.MoveTowards(_danger[s], target[s], rate * dt);
            }

            // V-9: 操作している人が 1 人だけのときの速さ。
            float speedTarget = 0f;
            if (locals == 1)
            {
                CharacterState state = _feed.GetState(single);
                var velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
                speedTarget = SpeedStrength(velocity.magnitude, _speedLow, _speedHigh);
                UpdateFocus(state, velocity);
            }
            _speed01 = Mathf.MoveTowards(_speed01, speedTarget, (speedTarget > _speed01 ? 6f : 3f) * dt);
            UpdateLines(now, dt, locals == 1);
            UpdateWind(dt);
            // 撃破の瞬間は、試合の後のリプレイ（決着の場面・ハイライト）でも見せる。
            _battle.Update(_camera, IsActive() || InstantReplay.ShowingOn(_feed));
        }

        private bool IsActive()
        {
            if (InstantReplay.ShowingOn(_feed))
            {
                return false;
            }
            MatchRules rules = _feed.Rules;
            if (rules == null)
            {
                return true;
            }
            MatchState match = _feed.Match;
            if (rules.IsTimeAttack && match.ClearTick >= 0)
            {
                // 最後のコインを取った後（クリアの札の間）は、落ちても撃破の演出を出さない。
                return false;
            }
            MatchPhase phase = MatchFlow.PhaseAt(rules, match, _feed.CurrentTick);
            return phase == MatchPhase.Playing || phase == MatchPhase.Overtime;
        }

        // 線を流す中心（キャラクターの画面の位置。GUI の座標）と、流れる向き（進む向きの逆）。
        private void UpdateFocus(in CharacterState state, Vector2 velocity)
        {
            if (_camera == null)
            {
                _focus = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                _flow = velocity.sqrMagnitude > 0.01f ? new Vector2(-velocity.x, velocity.y).normalized : Vector2.zero;
                return;
            }
            var world = new Vector3(state.Position.X, state.Position.Y, state.Position.Z);
            Vector3 a = _camera.WorldToScreenPoint(world);
            Vector3 b = _camera.WorldToScreenPoint(world + new Vector3(velocity.x, velocity.y, 0f) * 0.05f);
            if (a.z <= 0f || b.z <= 0f)
            {
                return;
            }
            _focus = new Vector2(a.x, Screen.height - a.y);
            var dir = new Vector2(b.x - a.x, -(b.y - a.y));
            _flow = dir.sqrMagnitude > 1e-4f ? -dir.normalized : Vector2.zero;
        }

        private void UpdateLines(float now, float dt, bool allowed)
        {
            for (int i = _lines.Count - 1; i >= 0; i--)
            {
                Line line = _lines[i];
                if (now - line.Born >= _lineSeconds)
                {
                    _lines.RemoveAt(i);
                    continue;
                }
                line.Center += line.Velocity * dt;
                _lines[i] = line;
            }
            float amount = allowed ? _speed01 * AccessibilitySettings.Current.Shake01 : 0f;
            if (amount <= 0.01f || _flow == Vector2.zero)
            {
                _spawnCarry = 0f;
                return;
            }
            _spawnCarry += amount * _linesPerSecond * dt;
            float h = Screen.height;
            float angle = Mathf.Atan2(_flow.y, _flow.x) * Mathf.Rad2Deg;
            while (_spawnCarry >= 1f && _lines.Count < MaxLines)
            {
                _spawnCarry -= 1f;
                // キャラクターの周りの輪の中（真ん中は空ける）。進む向きの前の方に少し多く出す。
                float around = Random.Range(0f, Mathf.PI * 2f);
                float radius = h * Random.Range(0.16f, 0.58f);
                var offset = new Vector2(Mathf.Cos(around), Mathf.Sin(around)) * radius - _flow * h * 0.08f;
                _lines.Add(new Line
                {
                    Center = _focus + offset,
                    Velocity = _flow * h * Random.Range(1.6f, 2.6f) * (0.6f + 0.4f * _speed01),
                    Angle = angle,
                    Length = h * Random.Range(0.08f, 0.2f) * (0.5f + 0.5f * _speed01),
                    Width = Random.Range(1.5f, 3.5f) * h / 1080f,
                    Born = now,
                    Strength = Random.Range(0.45f, 1f) * amount,
                });
                LinesSpawned++;
            }
            _spawnCarry = Mathf.Min(_spawnCarry, 1f);
        }

        private void UpdateWind(float dt)
        {
            if (_audio == null)
            {
                _audio = FindFirstObjectByType<GameAudio>();
            }
            if (_wind.clip == null && _audio != null)
            {
                _wind.clip = _audio.ClipOf(SoundId.SpeedWind);
            }
            float target = 0f;
            if (_audio != null && !_audio.EffectsMuted && _wind.clip != null)
            {
                target = _windVolume * Mathf.Pow(_speed01, 1.4f) * _audio.EffectsVolume;
            }
            _wind.volume = Mathf.MoveTowards(_wind.volume, target, (target > _wind.volume ? 1.5f : 1f) * dt);
            _wind.pitch = 0.9f + 0.3f * _speed01;
            if (_wind.volume > 0.001f && !_wind.isPlaying && _wind.clip != null)
            {
                _wind.Play();
            }
            else if (_wind.volume <= 0.001f && _wind.isPlaying)
            {
                _wind.Stop();
            }
        }

        private void OnGUI()
        {
            // 重なりの順は Layout のイベントのときの値で決まるので、描かずに返る前に入れる。
            GUI.depth = Depth;
            if (Event.current.type != EventType.Repaint || _edgeH == null)
            {
                return;
            }
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            DrawEdges();
            DrawLines();
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        private void DrawEdges()
        {
            float w = Screen.width;
            float h = Screen.height;
            float flash = AccessibilitySettings.Current.Flash01;
            for (int s = 0; s < SideCount; s++)
            {
                float d = _danger[s];
                if (d < 0.01f)
                {
                    continue;
                }
                // とても危ないときは脈打つ（1 秒に 2.4 回）。
                float pulse = d > 0.55f ? 0.3f * flash * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 4.8f)) * (d - 0.55f) / 0.45f : 0f;
                float alpha = Mathf.Clamp01(0.55f * d + pulse);
                float thick = h * _dangerThickness * (0.35f + 0.65f * d);
                Color c = _dangerColor;
                // 太く薄い層と、縁に寄った濃い層を重ねる（縁ほど濃い）。
                for (int layer = 0; layer < 2; layer++)
                {
                    float t = layer == 0 ? thick : thick * 0.35f;
                    GUI.color = new Color(c.r, c.g, c.b, layer == 0 ? alpha * 0.7f : alpha);
                    switch ((Side)s)
                    {
                        case Side.Left:
                            GUI.DrawTexture(new Rect(0f, 0f, t, h), _edgeH);
                            break;
                        case Side.Right:
                            GUI.DrawTextureWithTexCoords(new Rect(w - t, 0f, t, h), _edgeH, new Rect(1f, 0f, -1f, 1f));
                            break;
                        case Side.Top:
                            GUI.DrawTexture(new Rect(0f, 0f, w, t), _edgeV);
                            break;
                        default:
                            GUI.DrawTextureWithTexCoords(new Rect(0f, h - t, w, t), _edgeV, new Rect(0f, 1f, 1f, -1f));
                            break;
                    }
                }
            }
        }

        private void DrawLines()
        {
            float now = Time.unscaledTime;
            Matrix4x4 baseMatrix = GUI.matrix;
            foreach (Line line in _lines)
            {
                float k = (now - line.Born) / _lineSeconds;
                float alpha = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * line.Strength;
                if (alpha <= 0.01f)
                {
                    continue;
                }
                GUI.matrix = baseMatrix;
                GUIUtility.RotateAroundPivot(line.Angle, line.Center);
                // 光（太く薄い）と芯（細く明るい）。
                GUI.color = new Color(0.6f, 0.9f, 1f, alpha * 0.28f);
                GUI.DrawTexture(new Rect(line.Center.x - line.Length * 0.5f, line.Center.y - line.Width * 1.6f, line.Length, line.Width * 3.2f), _streak);
                GUI.color = new Color(1f, 1f, 1f, alpha * 0.85f);
                GUI.DrawTexture(new Rect(line.Center.x - line.Length * 0.5f, line.Center.y - line.Width * 0.5f, line.Length, line.Width), _streak);
            }
            GUI.matrix = baseMatrix;
        }

        // 縁のグラデーション（horizontal なら左の端、そうでなければ上の端がいちばん濃い）。
        private static Texture2D CreateEdge(int width, int height, bool horizontal)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = horizontal ? "DangerEdgeH" : "DangerEdgeV",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            int n = horizontal ? width : height;
            var pixels = new Color32[width * height];
            for (int i = 0; i < n; i++)
            {
                // 端からの距離（0〜1）。GUI では絵のいちばん上の行が上に描かれる。
                float u = horizontal ? (i + 0.5f) / n : 1f - (i + 0.5f) / n;
                float alpha = Mathf.Pow(1f - u, 2.2f);
                var c = new Color(1f, 1f, 1f, alpha);
                if (horizontal)
                {
                    pixels[i] = c;
                }
                else
                {
                    pixels[i * width] = c;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }

        // 速さの線: 前の端は尖って透明、35% の所で太く明るく、後ろの端へ細く透明になる（メニューの SpeedLines と同じ形）。
        private static Texture2D CreateStreak()
        {
            const int width = 128;
            const int height = 16;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "SpeedStreak",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float along = u < 0.35f ? u / 0.35f : 1f - (u - 0.35f) / 0.65f;
                    float half = Mathf.Lerp(0.15f, 1f, along);
                    float v = Mathf.Abs((y + 0.5f) / height * 2f - 1f);
                    float across = Mathf.Clamp01(1f - v / Mathf.Max(0.05f, half));
                    pixels[y * width + x] = new Color(1f, 1f, 1f, along * across * across);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }
    }
}
