using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ギミック（StageZoneAuthoring）の動く見た目（表示だけ。シミュレーションには関係しない）。
    /// - ジャンプ台: 向きへ流れる「^」の印。
    /// - 上昇気流: 下から上へ流れる筋。
    /// - 加速リング: 輪と、中心から両方向へ流れる「&lt; &gt;」の印（両方向に効く）。
    /// - スピードレーン: 縁の枠と、向きへ流れる「&gt;」の列。発射台: 明るい枠と、向きへ速く流れる「^」。
    /// - バンパー: 脈打つ二重の枠。氷: 表面の線と、横切るきらめき。低重力: 薄い枠と、ゆっくり昇る粒。
    /// - 風: 向きへ流れる筋。周期のある風は、吹いている間だけ流れ、吹き始める 1 秒前（予告の長さがあればその長さ）から予告する。
    /// - 周期のある発射台（間欠泉）: 噴いている間だけ噴き出しの見た目を出し、噴く前は予告する。噴いた瞬間に音。
    /// - 予告はどれも、当たる範囲に黄色の斜線と「三角形の中にエクスクラメーションマーク」の記号（WarningOverlay。ユーザーの要望、2026-10-20）。
    /// - ワープゲート: 回る輪と、中へ吸い込まれる輪。出口にも小さな輪。
    /// - 危険（溶岩流・つらら）: 予告の間は当たる柱の全体を予告して警告音（つららは鳴らさない）、噴いている間は柱の見た目と昇る（落ちる）筋。
    /// - 吹雪: 予告の間は凍る所（影にならない所）だけを予告し、画面の上に BLIZZARD の文字と警告音。吹いている間は白い幕と、向きへ流れる
    ///   雪の筋。
    /// 動くギミックは、見た目の子（_moving）を試合のティック数で動かす（この物体は動かさない。ギミックの範囲はこの物体の位置から決まる）。
    /// 線は起動時にこの物体の子として作る。流れる印の動きは Time.time で決める（巻き戻しとは関係ない）。周期・動き・ランダムな位置は、
    /// シミュレーションと同じ試合のティック数と試合の種で決める（表示する試合がなければ、起動からの時間と種 0。メニューの背景など）。
    /// </summary>
    [RequireComponent(typeof(StageZoneAuthoring))]
    public sealed class StageZoneView : MonoBehaviour
    {
        /// <summary>見た目の種類（同じ種類のギミックの見せ方を変える。ユーザーの要望、2026-10-26）。</summary>
        public enum ZoneLook
        {
            /// <summary>種類ごとのふつうの見た目。</summary>
            Default = 0,

            /// <summary>危険を雷にする（上から下へ走るぎざぎざの稲妻。恐怖の館の落雷）。</summary>
            Lightning = 1,

            /// <summary>風を水の流れにする（速く長い筋。キッチンの排水溝）。</summary>
            Flow = 2,

            /// <summary>危険を炎にする（オーブンの口から噴き出す炎の舌。線は出さない。2026-11-20 の要望）。</summary>
            Flame = 3,

            /// <summary>危険を溶岩の噴泉にする（下から噴き上がる光る溶岩と飛び散る塊・煙。線は出さない。2026-11-20 の要望）。</summary>
            Lava = 4,

            /// <summary>周期のある発射台・風を湯気にする（白い湯気としぶき。火山の間欠泉・やかんの湯気。線は出さない。2026-11-20 の方針）。</summary>
            Steam = 5,

            /// <summary>危険を落ちてくるつららにする（天井のつららが落ちて床で砕ける。線は出さない。IcicleFallView。2026-11-20 の方針）。</summary>
            Icicle = 6,

            /// <summary>上昇気流をつむじ風にする（回りながら昇る塵の柱。線は出さない。2026-11-20 の方針）。</summary>
            DustDevil = 7,

            /// <summary>
            /// いつも効く電気の危険をプラズマ球にする（ガラスの球の中の光の筋。枠は出さない。PlasmaGlobeView。2026-11-20 の方針。
            /// 前は跳ね返す物だったが、見た目に合わせて触れると感電する危険にした）。
            /// </summary>
            Plasma = 8,

            /// <summary>
            /// 危険を転がる噴石にする（ひび割れて奥が光る溶岩の塊が、奥の山の向こうから飛び出して斜面を転がり、遊ぶ面を横切る。枠は
            /// 出さない。RollingBombView・Airerage/MagmaRock。2026-11-20 の方針。前は浮かぶ跳ね返す物だった）。
            /// </summary>
            MagmaRock = 9,

            /// <summary>
            /// 周期のある発射台をトースターにする（焼いている間は溝の電熱線が光り、効き始めにパンが跳ね上がる。枠と印は出さない。
            /// ToasterView。2026-11-20 の方針）。
            /// </summary>
            Toaster = 10,

            /// <summary>危険をレーザーの網にする（両端の装置の間の細い赤い光線と、光線できらめくちり。枠と印は出さない。LaserGridView）。</summary>
            Laser = 11,

            /// <summary>
            /// いつも吹く縦の風を気送管にする（丸いガラスの管・継ぎ目の金具・下の送風機と、空気に押されて昇る筒〈キャリア〉と紙くず。
            /// 筋は出さない。PneumaticTubeView。2026-11-21 の方針）。
            /// </summary>
            Pneumatic = 12,

            /// <summary>
            /// 周期のある発射台を投石機にする（巻き上げで腕を引き絞り、効き始めに腕が跳ね上がって緩衝材の横木に当たり、かごの中の人と
            /// かぼちゃを放る。枠と印は出さない。CatapultView。2026-11-21 の方針。前はいつも効く発射台だった）。
            /// </summary>
            Catapult = 13,

            // 14（鬼火の輪）と 15（荷役の網）は、ステージの仕掛け（StageTrapKind.WispRing）と動く足場（StagePlatformKind.Hoist）に
            // 作り直した（2026-11-21 の要望）。番号は使わない。

            /// <summary>
            /// ワープゲートをワームホールの口にする（球に見える口の周りで後ろの景色が重力レンズでゆがみ、口の中に向こう側の景色が映る。
            /// 線の輪は出さない。Airerage/Wormhole・WormholeView。2026-11-21 の方針。判定も丸い〈StageZone.Round〉）。
            /// </summary>
            Wormhole = 16,

            /// <summary>
            /// 無重力を宇宙船の中の無重力にする（漂う工具・袋・水の玉と手すり。枠は出さず、光を受けて漂う塵だけ。MicrogravityView。
            /// 2026-11-21 の方針）。
            /// </summary>
            Microgravity = 17,

            /// <summary>
            /// 加速リングを電磁コイルの加速器にする（コイル 3 つが通る人の位置に合わせて順に光る。線の輪と矢印は出さない。
            /// CoilAcceleratorView。2026-11-21 の方針）。
            /// </summary>
            Coil = 18,

            /// <summary>
            /// ワープゲートをどんでん返し（からくり屋敷の回る壁の板。触れると板が回って壁の向こうへ移る。線の輪と渦は出さない。
            /// 2026-11-30 の要望で作った新しいステージ）。
            /// </summary>
            Revolving = 19,

            /// <summary>跳ね返す物をクラゲにする（水族館。ゆっくり浮き沈みする光るクラゲ。枠は出さない。2026-11-30）。</summary>
            Jellyfish = 20,

            /// <summary>
            /// 周期のある発射台をししおどしにする（からくり屋敷の庭。水がたまって竹が傾き、水を吐いて跳ね戻る瞬間に、竹の口の上の人を
            /// 打ち上げて「カコーン」と鳴る。枠と印は出さない。ShishiOdoshiView。2026-11-30）。
            /// </summary>
            ShishiOdoshi = 21,

            /// <summary>危険を落ちてくるいがぐりにする（秋の森の栗の木。枝のいがぐりが揺れて落ちる。つららと同じ動き。2026-11-30）。</summary>
            Chestnut = 22,

            /// <summary>
            /// 下水道の放流（路地裏。2026-12-01 の要望）: 周期のある水を、流れ込んで満ちる濁流にする（水位が上がり、泡と白波としぶきと
            /// 流れていくごみ。FloodSurgeView）。同じ周期の風（水の中の流れ）は筋を出さず、予告の斜線・向きの矢印・画面の上の帯
            /// （ConfigureAlarm）とサイレンだけを出す。
            /// </summary>
            Flood = 23,

            /// <summary>
            /// 管の中を満たして流れる水（キッチンの排水溝。2026-12-01 の要望: 水中判定に）。水の見た目（断面・流れの筋・泡）はステージの
            /// 飾りが描くので、水面の線と泡の線は出さない。
            /// </summary>
            PipeFlow = 24,
        }

        private const int RingSegments = 40;

        /// <summary>周期のある風が吹き始める何秒前から知らせるか（予告の長さを決めていないとき）。</summary>
        private const float GustWarningSeconds = 1f;

        /// <summary>予告の点滅の速さ（1 秒あたり）。</summary>
        private const float WarningBlinkPerSecond = 4f;

        [Tooltip("予告の斜線と記号の材質（Sprites/Default。線にも使う）")]
        [SerializeField] private Material _lineMaterial;
        [Tooltip("線（印・輪・筋）だけに使う光る線の材質（D-97。なければ _lineMaterial）")]
        [SerializeField] private Material _glowMaterial;
        [Tooltip("風（上昇気流・風）の筋を線で描くか（D-97 の風の見た目では、筋は風の柱の材質が描くので描かない）")]
        [SerializeField] private bool _windLines = true;
        [SerializeField] private Color _color = new Color(0.3f, 1f, 0.45f);
        [Tooltip("印が流れる周期（秒）")]
        [SerializeField] private float _period = 0.9f;
        [Tooltip("効いている間だけ出す見た目（溶岩の柱、蒸気、吹雪の幕など。なくてもよい）")]
        [SerializeField] private GameObject _activeVisual;
        [Tooltip("効いている間に開く扉の蝶番（なければ使わない）と、開く角度（度）")]
        [SerializeField] private Transform _hinge;
        [SerializeField] private float _hingeOpenDegrees = 40f;
        private float _hingeOpen;
        [Tooltip("予告の間に警告音を鳴らすか（危険と吹雪。つららは鳴らさない。ユーザーの要望、2026-10-20）")]
        [SerializeField] private bool _warningSound = true;
        [Tooltip("動くギミックで、一緒に動かす見た目の親（なくてもよい）")]
        [SerializeField] private Transform _moving;
        [Tooltip("見た目の種類（雷・水の流れ）")]
        [SerializeField] private ZoneLook _look;

        private readonly List<LineRenderer> _marks = new List<LineRenderer>();
        // 周期のある風の予告で、吹く向きを知らせる「>」（風の筋を線で描かないステージでも出す）。
        private readonly List<LineRenderer> _warningArrows = new List<LineRenderer>();
        private StageZoneAuthoring _zone;
        private LineRenderer _ring;
        private LineRenderer _inner;
        private LineRenderer _exit;
        private Vector2 _direction;
        private StageZone _core;
        private ISimulationFeed _feed;

        [SerializeField] private bool _shaderWater;
        private GameAudio _audio;
        private float _nextFeedSearch;
        private int _lastTick = int.MinValue;
        private float _lastTickChangedAt;
        private int _warnedCycle = int.MinValue;
        private int _roaredCycle = int.MinValue;
        private int _soundedCycle = int.MinValue;
        // 画面の上の予告の帯の残り秒（吹雪と、帯の文 _alarmText を決めたギミック。0 なら出さない）。
        private int _alarmCountdown;
        [Tooltip("予告の間に画面の上に出す帯の文（{0} は残りの秒数。空なら出さない。吹雪は空でも出す）")]
        [SerializeField] private string _alarmText;
        private GUIStyle _bannerStyle;
        private WarningOverlay _overlay;
        private readonly List<Rect> _warningAreas = new List<Rect>();
        private readonly List<Vector2> _warningIcons = new List<Vector2>();
        private List<Rect> _exposedAreas;
        private List<Vector2> _exposedIcons;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Material lineMaterial, Color color)
        {
            _lineMaterial = lineMaterial;
            _color = color;
        }

        /// <summary>
        /// 線を光る線の材質で描き、風の筋を線で描かない（D-97。シーンのビルダー用）。予告の斜線と記号は _lineMaterial のまま（光る線の
        /// 材質で描くと、斜線の絵の代わりに光の塊が出た。2026-11-17 の指摘）。
        /// </summary>
        public void ConfigureGlow(Material glowMaterial, bool windLines)
        {
            _glowMaterial = glowMaterial;
            _windLines = windLines;
        }

        /// <summary>
        /// 水をシェーダー（Airerage/Water）で描く（2026-11-18 の要望: 水の表現をリアルに）。水面の線はシェーダーが描くので線は出さない
        /// （シーンのビルダー用）。出入りのしぶきは、水色のギザギザした星のように見えたので消した（2026-11-18 の要望）。
        /// </summary>
        public void ConfigureWater()
        {
            _shaderWater = true;
        }

        /// <summary>水をシェーダーで描くか（テスト用）。</summary>
        public bool ShaderWater => _shaderWater;

        /// <summary>線を描く材質（テスト用）。</summary>
        public Material LineMaterial => _glowMaterial != null ? _glowMaterial : _lineMaterial;

        /// <summary>予告の斜線と記号の材質（テスト用）。</summary>
        public Material OverlayMaterial => _lineMaterial;

        /// <summary>風の筋の線を描くか（風のシェーダーで風を描くステージでは描かない。テスト用）。</summary>
        public bool WindLines => _windLines;

        /// <summary>効いている間だけ出す見た目を決める（シーンのビルダー用）。</summary>
        public void ConfigureActiveVisual(GameObject visual)
        {
            _activeVisual = visual;
        }

        /// <summary>
        /// 効き始めると開き、終わると閉じる扉を決める（オーブンの扉。下の辺の蝶番の周り〈ローカルの X の軸〉に openDegrees 度、手前へ倒れる。
        /// シーンのビルダー用。2026-11-20 の要望: 発動と同時にオーブンの口が開き、中から炎が噴き出す）。
        /// </summary>
        public void ConfigureHinge(Transform hinge, float openDegrees)
        {
            _hinge = hinge;
            _hingeOpenDegrees = openDegrees;
        }

        /// <summary>扉の開き具合（0〜1。テスト用）。</summary>
        public float HingeOpen => _hingeOpen;

        /// <summary>予告の間に警告音を鳴らすかを決める（シーンのビルダー用）。</summary>
        public void ConfigureWarningSound(bool sound)
        {
            _warningSound = sound;
        }

        /// <summary>
        /// 予告の間に、吹雪と同じ画面の上の帯とサイレンを出す（text の {0} は残りの秒数。シーンのビルダー用。下水道の放流。
        /// 2026-12-01 の要望: 放流の警告をブリザードと同じ種類に）。
        /// </summary>
        public void ConfigureAlarm(string text)
        {
            _alarmText = text;
        }

        /// <summary>予告の帯の文（テスト用）。</summary>
        public string AlarmText => _zone != null && _zone.Kind == StageZoneKind.Blizzard && string.IsNullOrEmpty(_alarmText) ? BlizzardAlarm : _alarmText;

        private const string BlizzardAlarm = "BLIZZARD IN {0} — TAKE COVER!";

        /// <summary>見た目の種類を決める（シーンのビルダー用）。</summary>
        public void ConfigureLook(ZoneLook look)
        {
            _look = look;
        }

        /// <summary>見た目の種類（テスト用）。</summary>
        public ZoneLook Look => _look;

        /// <summary>予告の表示（周期のあるギミックだけ。テスト用）。</summary>
        public WarningOverlay Warning => _overlay;

        /// <summary>予告の間に警告音を鳴らすか（テスト用）。</summary>
        public bool WarningSound => _warningSound;

        /// <summary>動くギミックで、一緒に動かす見た目の親を決める（シーンのビルダー用）。</summary>
        public void ConfigureMoving(Transform moving)
        {
            _moving = moving;
        }

        /// <summary>今、効いているように見せているか（テスト用。周期のないギミックでは常に true）。</summary>
        public bool ShowsActive { get; private set; } = true;

        /// <summary>今、予告を見せているか（テスト用）。</summary>
        public bool ShowsWarning { get; private set; }

        /// <summary>見た目の今の中心（動くギミックは動いた位置。テスト用）。</summary>
        public Vector3 ShownCenter { get; private set; }

        /// <summary>危険の柱の今の横の範囲（予告か噴いている間。テスト用）。</summary>
        public Vector2 ShownColumn { get; private set; }

        /// <summary>効き始めてからのティック数（効いている間だけ。止んでいる間は -1）。落ちてくるつらら・落雷の段階の表示に使う。</summary>
        public int ActiveElapsedTicks { get; private set; } = -1;

        /// <summary>周期のある危険が次に効き始めるまでのティック数（効いている間といつも効く物は 0。転がる噴石の時間割に使う）。</summary>
        public int TicksUntilActive { get; private set; }

        /// <summary>Core のギミック（表示が落ちてくる物の帯 FallBand などを読む）。</summary>
        public StageZone CoreZone => _core;

        /// <summary>THIEF が奪って置いたギミックの写しか（StageZoneAuthoring.IsCopy）。</summary>
        public bool IsCopy => _zone != null && _zone.IsCopy;

        /// <summary>表示する試合（見つかっていなければ null。メニューの背景など）。網が乗った人を、鬼火の輪がくぐった人を見るのに使う。</summary>
        public ISimulationFeed Feed => _feed != null && _feed.CharacterCount > 0 && !(_feed is MonoBehaviour gone && gone == null) ? _feed : null;

        private void Awake()
        {
            _zone = GetComponent<StageZoneAuthoring>();
            _direction = _zone.Kind == StageZoneKind.Updraft || _zone.Direction == Vector2.zero ? Vector2.up : _zone.Direction.normalized;
            try
            {
                _core = _zone.ToZone();
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"{name}: ギミックの設定が不正です: {e.Message}", this);
                enabled = false;
                return;
            }
            switch (_zone.Kind)
            {
                case StageZoneKind.JumpPad:
                    for (int i = 0; i < 3; i++)
                    {
                        _marks.Add(CreateLine($"Chevron{i + 1}", 3, 0.12f));
                    }
                    break;
                case StageZoneKind.Updraft:
                    CreateDraftStreaks();
                    break;
                case StageZoneKind.Gust when IsSteadyDraft:
                    // いつも吹いている縦の風は、上昇気流と同じ見た目（ユーザーの要望、2026-10-29）。
                    CreateDraftStreaks();
                    break;
                case StageZoneKind.Gust when !_windLines:
                    break;
                case StageZoneKind.BoostRing when _look == ZoneLook.Coil:
                case StageZoneKind.Warp when _look == ZoneLook.Wormhole:
                case StageZoneKind.Warp when _look == ZoneLook.Revolving:
                case StageZoneKind.Bumper when _look == ZoneLook.Jellyfish:
                    // 見た目の物体（CoilAcceleratorView・WormholeView・どんでん返しの板・クラゲ）で見せる。線は作らない。
                    break;
                case StageZoneKind.LowGravity when _look == ZoneLook.Microgravity:
                    // 枠は出さず、漂う塵だけ（漂う物は MicrogravityView）。
                    int dust = Mathf.Clamp(Mathf.RoundToInt(_zone.Size.x * _zone.Size.y / 8f), 8, 32);
                    for (int i = 0; i < dust; i++)
                    {
                        _marks.Add(CreateLine($"Dust{i + 1}", 2, 0.05f));
                    }
                    break;
                case StageZoneKind.BoostRing:
                    _ring = CreateLine("Ring", RingSegments, 0.16f);
                    _ring.loop = true;
                    for (int i = 0; i < 4; i++)
                    {
                        _marks.Add(CreateLine($"Arrow{i + 1}", 3, 0.14f));
                    }
                    break;
                case StageZoneKind.SpeedLane:
                    _ring = CreateBox("Edge", 0.06f);
                    int chevrons = Mathf.Clamp(Mathf.RoundToInt(Extent(_direction) / 1.1f), 3, 14);
                    for (int i = 0; i < chevrons; i++)
                    {
                        _marks.Add(CreateLine($"Chevron{i + 1}", 3, 0.1f));
                    }
                    break;
                case StageZoneKind.Launcher:
                    _ring = CreateBox("Frame", 0.12f);
                    for (int i = 0; i < 4; i++)
                    {
                        _marks.Add(CreateLine($"Chevron{i + 1}", 3, 0.16f));
                    }
                    break;
                case StageZoneKind.Bumper:
                    _ring = CreateBox("Outer", 0.14f);
                    _inner = CreateBox("Inner", 0.07f);
                    break;
                case StageZoneKind.Gust:
                    int gustStreaks = Mathf.Clamp(Mathf.RoundToInt(Extent(new Vector2(_direction.y, -_direction.x)) / 0.9f), 2, 10);
                    for (int i = 0; i < gustStreaks * 2; i++)
                    {
                        _marks.Add(CreateLine($"Streak{i + 1}", 2, GustStreakWidth));
                    }
                    break;
                case StageZoneKind.Ice:
                    _ring = CreateLine("Surface", 2, 0.06f);
                    for (int i = 0; i < 3; i++)
                    {
                        _marks.Add(CreateLine($"Glint{i + 1}", 2, 0.08f));
                    }
                    break;
                case StageZoneKind.LowGravity:
                    _ring = CreateBox("Edge", 0.12f);
                    _inner = CreateBox("InnerEdge", 0.05f);
                    int motes = Mathf.Clamp(Mathf.RoundToInt(_zone.Size.x * _zone.Size.y / 6f), 10, 48);
                    for (int i = 0; i < motes; i++)
                    {
                        _marks.Add(CreateLine($"Mote{i + 1}", 2, 0.12f));
                    }
                    break;
                case StageZoneKind.Warp:
                    _ring = CreateLine("Ring", RingSegments, 0.18f);
                    _ring.loop = true;
                    for (int i = 0; i < 3; i++)
                    {
                        LineRenderer swirl = CreateLine($"Swirl{i + 1}", RingSegments, 0.08f);
                        swirl.loop = true;
                        _marks.Add(swirl);
                    }
                    _exit = CreateLine("Exit", RingSegments, 0.08f);
                    _exit.loop = true;
                    break;
                case StageZoneKind.Hazard:
                    _ring = CreateBox("Outline", 0.14f);
                    for (int i = 0; i < 8; i++)
                    {
                        _marks.Add(CreateLine($"Streak{i + 1}", 2, 0.16f));
                    }
                    break;
                case StageZoneKind.Water:
                    // 揺れる水面の線と、上がっていく泡。
                    _ring = CreateLine("Surface", WaterPoints, 0.08f);
                    for (int i = 0; i < 10; i++)
                    {
                        _marks.Add(CreateLine($"Bubble{i + 1}", 2, 0.1f));
                    }
                    break;
                case StageZoneKind.Blizzard:
                    _ring = CreateBox("Outline", 0.18f);
                    int flakes = Mathf.Clamp(Mathf.RoundToInt(_zone.Size.x * _zone.Size.y / 40f), 12, 60);
                    for (int i = 0; i < flakes; i++)
                    {
                        _marks.Add(CreateLine($"Snow{i + 1}", 2, 0.1f));
                    }
                    break;
                case StageZoneKind.Grab:
                    // 端で待っている間の、次に向かう方への控えめな矢印（「>」を 3 つ。2026-11-20 の要望）。
                    for (int i = 0; i < 3; i++)
                    {
                        LineRenderer chevron = CreateLine($"NextArrow{i + 1}", 3, 0.12f);
                        chevron.enabled = false;
                        _marks.Add(chevron);
                    }
                    break;
            }
            if (_zone.Kind == StageZoneKind.Gust && _core.Period > 0 && !IsSteadyDraft)
            {
                for (int i = 0; i < WarningArrowCount; i++)
                {
                    LineRenderer arrow = CreateLine($"WarningArrow{i + 1}", 3, 0.2f);
                    arrow.numCornerVertices = 2;
                    arrow.enabled = false;
                    _warningArrows.Add(arrow);
                }
            }
            if (_core.Period > 0 && _lineMaterial != null && !(_zone.Kind == StageZoneKind.Water && _look == ZoneLook.Flood))
            {
                // 予告の表示（黄色の斜線と警告の記号。吹雪と放流の流れはキャラクターの前に、ほかはギミックの見た目の前に出す。放流の水は
                // 流れの風が予告する）。
                var overlay = new GameObject("Warning");
                overlay.transform.SetParent(transform, false);
                _overlay = overlay.AddComponent<WarningOverlay>();
                bool front = _zone.Kind == StageZoneKind.Blizzard || _look == ZoneLook.Flood;
                _overlay.Initialize(_lineMaterial, front ? -2.6f : -0.7f);
            }
        }

        // 予告の表示を出す（ShowsWarning も合わせる）。
        private void ShowWarning(bool warning)
        {
            ShowsWarning = warning;
            if (_overlay == null)
            {
                return;
            }
            if (!warning)
            {
                _overlay.Hide();
                return;
            }
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.6f));
            _overlay.Show(_warningAreas, _warningIcons, pulse);
        }

        // 範囲全体を予告する（記号は真ん中）。
        private void WarnWholeZone(Vector3 center, Vector2 half)
        {
            _warningAreas.Clear();
            _warningIcons.Clear();
            _warningAreas.Add(new Rect(center.x - half.x, center.y - half.y, half.x * 2f, half.y * 2f));
            _warningIcons.Add(new Vector2(center.x, center.y));
        }

        // 範囲の、向き direction に沿った長さ。
        private float Extent(Vector2 direction)
        {
            return Mathf.Abs(direction.x) * _zone.Size.x + Mathf.Abs(direction.y) * _zone.Size.y;
        }

        private LineRenderer CreateBox(string name, float width)
        {
            LineRenderer line = CreateLine(name, 4, width);
            line.loop = true;
            return line;
        }

        private LineRenderer CreateLine(string name, int points, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _glowMaterial != null ? _glowMaterial : _lineMaterial;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.startWidth = line.endWidth = width;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void Update()
        {
            int tick = CurrentTick();
            Vector3 center = transform.position;
            if (_core.Moves)
            {
                System.Numerics.Vector2 travel = _core.Travel;
                var offset = new Vector3(travel.X, travel.Y, 0f) * _core.OffsetFraction(tick);
                center += offset;
                if (_moving != null)
                {
                    _moving.localPosition = offset;
                }
            }
            ShownCenter = center;
            Vector2 half = _zone.Size * 0.5f;
            float time = Time.time / Mathf.Max(0.05f, _period);
            switch (_zone.Kind)
            {
                case StageZoneKind.JumpPad:
                    RenderPad(center, half, time);
                    break;
                case StageZoneKind.Updraft:
                    RenderUpdraft(center, half, time);
                    break;
                case StageZoneKind.BoostRing:
                    if (_look != ZoneLook.Coil)
                    {
                        RenderRing(center, half, time);
                    }
                    break;
                case StageZoneKind.SpeedLane:
                    RenderLane(center, half, time);
                    break;
                case StageZoneKind.Launcher:
                    RenderLauncher(center, half, time, tick);
                    break;
                case StageZoneKind.Bumper:
                    if (_look != ZoneLook.Jellyfish)
                    {
                        RenderBumper(center, half, time);
                    }
                    break;
                case StageZoneKind.Gust:
                    RenderGust(center, half, time, tick);
                    break;
                case StageZoneKind.Ice:
                    RenderIce(center, half, time);
                    break;
                case StageZoneKind.LowGravity:
                    if (_look == ZoneLook.Microgravity)
                    {
                        RenderCabinDust(center, half);
                    }
                    else
                    {
                        RenderLowGravity(center, half, time);
                    }
                    break;
                case StageZoneKind.Warp:
                    if (_look != ZoneLook.Wormhole && _look != ZoneLook.Revolving)
                    {
                        RenderWarp(center, half, time);
                    }
                    break;
                case StageZoneKind.Hazard:
                    RenderHazard(center, half, time, tick);
                    break;
                case StageZoneKind.Blizzard:
                    RenderBlizzard(center, half, time, tick);
                    break;
                case StageZoneKind.Water:
                    RenderWater(center, half, tick);
                    break;
                case StageZoneKind.Grab:
                    // 悪魔の手の見た目は _moving の子（DemonHandView が指を動かす）。端で待つ間だけ、次に向かう方へ矢印。
                    RenderDwellArrows(center, half, tick);
                    break;
            }
        }

        private const int WaterPoints = 48;

        /// <summary>端で待っている間に出す、次に向かう向き（+1・-1。出していなければ 0。テスト用）。</summary>
        public int ShownDwellDirection { get; private set; }

        // 悪魔の手が端で待つ間: 次に動く向きへ、手の上で「>」が 3 つ流れる（控えめな黄色。待ち時間の終わりほど濃い）。
        private void RenderDwellArrows(Vector3 center, Vector2 half, int tick)
        {
            int direction = _core.DwellDirection(tick);
            ShownDwellDirection = direction;
            if (direction == 0)
            {
                foreach (LineRenderer line in _marks)
                {
                    line.enabled = false;
                }
                return;
            }
            Vector2 travel = new Vector2(_core.Travel.X, _core.Travel.Y).normalized * direction;
            Vector2 side = new Vector2(-travel.y, travel.x);
            float time = Time.time;
            for (int i = 0; i < _marks.Count; i++)
            {
                LineRenderer line = _marks[i];
                line.enabled = true;
                float phase = Mathf.Repeat(time * 1.6f + i / (float)_marks.Count, 1f);
                Vector2 tip = new Vector2(center.x, center.y + half.y + 0.9f) + travel * (half.x + 0.4f + phase * 1.8f);
                Vector2 back = tip - travel * 0.45f;
                line.SetPosition(0, new Vector3(back.x + side.x * 0.38f, back.y + side.y * 0.38f, WarningArrowDepth));
                line.SetPosition(1, new Vector3(tip.x, tip.y, WarningArrowDepth));
                line.SetPosition(2, new Vector3(back.x - side.x * 0.38f, back.y - side.y * 0.38f, WarningArrowDepth));
                SetLineColor(line, WarningArrowColor, 0.55f * Fade(phase));
            }
        }

        // 水面の波（ゆっくり揺れる線）と、水の中を上がっていく泡（シミュレーションの水面は動かない。見た目だけ）。
        private void RenderWater(Vector3 center, Vector2 half, int tick)
        {
            if (_look == ZoneLook.PipeFlow)
            {
                _ring.enabled = false;
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            if (_core.Period > 0)
            {
                // 周期で満ちる水（下水道の放流）: 水面の線と泡は出さない（FloodSurgeView が満ちる水を描く。予告は同じ周期の流れの風）。
                // 満ち始めにごう音を鳴らす（周期ごとに 1 回）。
                float level = PeriodicStrength(tick, out _, out int cycle);
                SetActiveVisual(level >= 1f);
                if (level >= 1f && cycle != _roaredCycle)
                {
                    _roaredCycle = cycle;
                    PlayInMatch(SoundId.FloodRoar, 0.85f);
                }
                _ring.enabled = false;
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            float top = center.y + half.y;
            if (_shaderWater)
            {
                _ring.enabled = false;
            }
            float t = Time.time;
            for (int i = 0; i < WaterPoints; i++)
            {
                float x = center.x - half.x + half.x * 2f * i / (WaterPoints - 1);
                float y = top + Mathf.Sin(x * 0.45f + t * 1.6f) * 0.08f + Mathf.Sin(x * 1.1f - t * 2.3f) * 0.04f;
                _ring.SetPosition(i, new Vector3(x, y, -2.5f));
            }
            SetColor(_ring, 0.8f);
            for (int i = 0; i < _marks.Count; i++)
            {
                float u = Mathf.Repeat(i * 0.618f, 1f);
                float phase = Mathf.Repeat(t * 0.3f + i * 0.37f, 1f);
                float x = center.x - half.x + u * half.x * 2f + Mathf.Sin(t * 2f + i) * 0.15f;
                float y = top - half.y * 2f * (1f - phase);
                _marks[i].SetPosition(0, new Vector3(x, y, -2.5f));
                _marks[i].SetPosition(1, new Vector3(x, y + 0.12f, -2.5f));
                SetColor(_marks[i], Fade(phase) * 0.6f);
            }
        }

        // 縁の枠と、向きへ流れる「>」の列。
        private void RenderLane(Vector3 center, Vector2 half, float time)
        {
            Box(_ring, center, half, 1f, 0.55f);
            Vector2 side = new Vector2(_direction.y, -_direction.x);
            float length = Extent(_direction);
            float width = Mathf.Min(Extent(side) * 0.8f, 0.8f);
            Vector2 start = new Vector2(center.x, center.y) - _direction * length * 0.5f;
            for (int i = 0; i < _marks.Count; i++)
            {
                float phase = Mathf.Repeat(time * 1.4f + i / (float)_marks.Count, 1f);
                Vector2 tip = start + _direction * (0.3f + phase * (length - 0.3f));
                Chevron(_marks[i], tip, _direction, side, width, Mathf.Min(width * 0.6f, 0.35f), Fade(phase) * 0.9f);
            }
        }

        // 明るい枠と、向きへ速く流れる「^」。周期のある発射台（間欠泉）は、噴いている間だけ流れ、噴く前は枠を点滅させる。
        private void RenderLauncher(Vector3 center, Vector2 half, float time, int tick)
        {
            float strength = PeriodicStrength(tick, out bool warning, out int cycle);
            SetActiveVisual(strength >= 1f);
            if (strength >= 1f && _core.Period > 0 && cycle != _soundedCycle)
            {
                _soundedCycle = cycle;
                // トースターはパンが跳ね上がる音（ばねのジャンプ台の音）。投石機は音を出さない（3.6 秒ごとに鳴ってうるさい。2026-11-26 の要望）。
                if (_look == ZoneLook.ShishiOdoshi)
                {
                    // ししおどしは竹が石を打つ「カコーン」。
                    PlayInMatch(SoundId.BambooClack, 0.8f);
                }
                else if (_look != ZoneLook.Catapult)
                {
                    PlayInMatch(_look == ZoneLook.Toaster ? SoundId.JumpPad : SoundId.Geyser, 0.7f);
                }
            }
            if (warning)
            {
                WarnWholeZone(center, half);
            }
            ShowWarning(warning);
            // 蒸気の噴出（ZoneLook.Steam）は湯気の粒だけで見せる（枠と流れる印は出さない。予告の斜線と記号はそのまま。2026-11-20 の方針）。
            float shown = _look == ZoneLook.Steam || _look == ZoneLook.Toaster || _look == ZoneLook.Catapult || _look == ZoneLook.ShishiOdoshi ? 0f : 1f;
            float frameAlpha = (_core.Period <= 0 ? 1f : 0.25f + 0.75f * strength) * shown;
            Box(_ring, center, half, 1f + 0.05f * Mathf.Sin(time * Mathf.PI * 4f), frameAlpha);
            Vector2 side = new Vector2(_direction.y, -_direction.x);
            float width = Mathf.Min(Mathf.Max(half.x, half.y) * 0.9f, 1.1f);
            Vector2 origin = new Vector2(center.x, center.y);
            float speed = _core.Period > 0 ? 4f : 2f;
            for (int i = 0; i < _marks.Count; i++)
            {
                float phase = Mathf.Repeat(time * speed + i / (float)_marks.Count, 1f);
                Vector2 tip = origin + _direction * (0.4f + phase * 3.5f);
                Chevron(_marks[i], tip, _direction, side, width, 0.5f, Fade(phase) * (warning ? 0f : strength) * shown);
            }
        }

        // 脈打つ二重の枠。
        private void RenderBumper(Vector3 center, Vector2 half, float time)
        {
            float pulse = Mathf.Sin(time * Mathf.PI * 2f);
            Box(_ring, center, half, 1f + 0.06f * pulse, 1f);
            Box(_inner, center, half, 0.7f - 0.08f * pulse, 0.5f + 0.3f * pulse);
        }

        // 向きへ流れる筋。周期のある風は、吹いている間だけ流れ、吹き始める前は吹く向きの黄色の矢印で知らせる。
        private void RenderGust(Vector3 center, Vector2 half, float time, int tick)
        {
            float strength = PeriodicStrength(tick, out bool warning, out int cycle);
            SetActiveVisual(strength >= 1f);
            if (warning)
            {
                WarnWholeZone(center, half);
                if (_look == ZoneLook.Flood)
                {
                    // 放流の流れは横に長い（ステージの外まで）ので、警告の記号を 20m ごとに並べる。
                    _warningIcons.Clear();
                    for (float x = center.x - half.x + 10f; x < center.x + half.x; x += 20f)
                    {
                        _warningIcons.Add(new Vector2(x, center.y));
                    }
                }
            }
            ShowWarning(warning);
            UpdateAlarm(tick, warning, cycle);
            if (_look == ZoneLook.Flood)
            {
                // 放流の流れ: 筋は出さず（濁流は水の FloodSurgeView が描く）、予告の向きの矢印だけ。
                RenderGustWarningArrows(center, half, time, warning);
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            if (IsSteadyDraft)
            {
                RenderDraft(center, half, time);
                return;
            }
            if (_look == ZoneLook.Steam || _look == ZoneLook.Pneumatic)
            {
                // 湯気（やかん・噴気孔）は湯気の粒だけで、気送管は昇る筒と紙くずで見せる（筋と吹く向きの矢印は出さない。予告の斜線と記号はそのまま）。
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            RenderGustWarningArrows(center, half, time, warning);
            if (warning)
            {
                // 予告の間は筋を流さない（矢印だけ）。
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            Vector2 side = new Vector2(_direction.y, -_direction.x);
            float length = Extent(_direction);
            float across = Extent(side);
            int columns = _marks.Count / 2;
            var min = new Vector2(center.x - half.x, center.y - half.y);
            var max = new Vector2(center.x + half.x, center.y + half.y);
            for (int i = 0; i < _marks.Count; i++)
            {
                int column = i % columns;
                float offset = ((column + 0.5f) / columns - 0.5f) * across;
                bool flow = _look == ZoneLook.Flow;
                float phase = Mathf.Repeat(time * (flow ? 2.4f : 0.9f) + i * 0.37f, 1f);
                Vector2 basePoint = new Vector2(center.x, center.y) + side * offset;
                float streak = Mathf.Min(flow ? 2.6f : 1.6f, length * (flow ? 0.35f : 0.25f));
                Vector2 from = basePoint + _direction * ((phase - 0.5f) * length);
                Vector2 to = from + _direction * streak;
                LineRenderer line = _marks[i];
                line.SetPosition(0, ToWorld(Vector2.Max(min, Vector2.Min(max, from))));
                line.SetPosition(1, ToWorld(Vector2.Max(min, Vector2.Min(max, to))));
                SetColor(line, Fade(phase) * 0.65f * strength);
            }
        }

        // 風の筋の太さ。
        private const float GustStreakWidth = 0.07f;

        // 予告の矢印の数（列は 1〜3。1 列に並ぶ数は WarningArrowCount / 列）。
        private const int WarningArrowCount = 12;

        private static readonly Color WarningArrowColor = new Color(1f, 0.84f, 0.05f, 1f);

        // 予告の矢印が流れる速さ（m/s）。
        private const float WarningArrowSpeed = 6f;

        // 予告の矢印の奥行き（予告の斜線より手前）。
        private const float WarningArrowDepth = -0.9f;

        /// <summary>予告の間に出している、吹く向きの矢印の数（テスト用）。</summary>
        public int WarningArrows { get; private set; }

        /// <summary>予告の矢印のうち 1 つ目の先の位置（世界の xy。テスト用。向きへ流れているかを見る）。</summary>
        public Vector2 FirstWarningArrowTip { get; private set; }

        /// <summary>予告の矢印の向き（世界の xy の単位ベクトル。テスト用）。</summary>
        public Vector2 WarningArrowDirection => _direction;

        // 予告の間は、吹く向きへゆっくり流れる黄色の「>」を並べて、これから吹く向きを知らせる（2026-11-18 の要望: ビル街の昼の上空の風は、
        // 同じ範囲に左向きと右向きが交互に吹くので、予告の斜線だけでは向きが分からない）。
        private void RenderGustWarningArrows(Vector3 center, Vector2 half, float time, bool warning)
        {
            if (_warningArrows.Count == 0)
            {
                return;
            }
            if (!warning)
            {
                if (WarningArrows > 0)
                {
                    foreach (LineRenderer arrow in _warningArrows)
                    {
                        arrow.enabled = false;
                    }
                }
                WarningArrows = 0;
                return;
            }
            Vector2 side = new Vector2(_direction.y, -_direction.x);
            float length = Extent(_direction);
            float across = Extent(side);
            int rows = Mathf.Clamp(Mathf.RoundToInt(across / 4f), 1, 3);
            int perRow = Mathf.Max(1, _warningArrows.Count / rows);
            float width = Mathf.Min(across / rows * 0.6f, 3f);
            float depth = width * 0.45f;
            float thickness = Mathf.Clamp(width * 0.09f, 0.12f, 0.3f);
            float pulse = 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(time * Mathf.PI * 1.6f));
            // 吹く向きへ秒速 WarningArrowSpeed m で流す（広い範囲でも速くなりすぎない）。
            float travel = Mathf.Max(1f, length - depth * 2f);
            float rate = Mathf.Min(0.5f, WarningArrowSpeed / travel);
            int shown = 0;
            for (int i = 0; i < _warningArrows.Count; i++)
            {
                LineRenderer line = _warningArrows[i];
                int row = i / perRow;
                if (row >= rows)
                {
                    line.enabled = false;
                    continue;
                }
                line.enabled = true;
                line.startWidth = line.endWidth = thickness;
                // 列ごとに半歩ずらし、吹く向きへゆっくり流す。
                float phase = Mathf.Repeat(time * rate + (i % perRow + (row % 2) * 0.5f) / perRow, 1f);
                float offset = ((row + 0.5f) / rows - 0.5f) * across;
                Vector2 tip = new Vector2(center.x, center.y) + side * offset + _direction * ((phase - 0.5f) * travel + depth * 0.5f);
                Vector2 back = tip - _direction * depth;
                // 予告の斜線（-0.7）より手前に描く。
                line.SetPosition(0, ToWorld(back + side * width * 0.5f, WarningArrowDepth));
                line.SetPosition(1, ToWorld(tip, WarningArrowDepth));
                line.SetPosition(2, ToWorld(back - side * width * 0.5f, WarningArrowDepth));
                SetLineColor(line, WarningArrowColor, pulse * Fade(phase));
                if (shown == 0)
                {
                    FirstWarningArrowTip = tip;
                }
                shown++;
            }
            WarningArrows = shown;
        }

        private static void SetLineColor(LineRenderer line, Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            line.startColor = line.endColor = color;
        }

        // 周期のあるギミックの見た目の強さ（0〜1）。効いている間は 1、止んでいる間は 0、効き始める前は点滅する（warning）。
        // cycle は効いている周期の番号（予告の間は次の周期の番号）。
        private float PeriodicStrength(int tick, out bool warning, out int cycle)
        {
            warning = false;
            if (_core.Period <= 0)
            {
                cycle = 0;
                TicksUntilActive = 0;
                return 1f;
            }
            _core.Cycle(tick, CurrentSeed(), out int index, out int start, out int next);
            if (index >= 0 && tick - start < _core.ActiveTicks)
            {
                cycle = index;
                ActiveElapsedTicks = tick - start;
                TicksUntilActive = 0;
                return 1f;
            }
            ActiveElapsedTicks = -1;
            cycle = index + 1;
            int untilActive = next - tick;
            TicksUntilActive = untilActive;
            int warningTicks = _core.Timing.WarningTicks > 0 ? _core.Timing.WarningTicks : SimTime.SecondsToTicks(GustWarningSeconds);
            if (untilActive <= warningTicks)
            {
                // 予告の間は、流れる印を止めて、黄色の斜線と警告の記号を出す（ShowWarning）。
                warning = true;
                return 0f;
            }
            return 0f;
        }

        // 予告の点滅（表示の時間で決める）。
        private static bool Blink()
        {
            return Mathf.Repeat(Time.unscaledTime * WarningBlinkPerSecond, 1f) < 0.55f;
        }

        // 扉: 効き始めたらすぐに開き（約 0.2 秒）、終わったらゆっくり閉じる（約 0.8 秒）。開くときは勢いよく、閉じるときはなめらかに。
        private void UpdateHinge(bool active)
        {
            if (_hinge == null)
            {
                return;
            }
            _hingeOpen = Mathf.MoveTowards(_hingeOpen, active ? 1f : 0f, Time.deltaTime * (active ? 5f : 1.25f));
            float eased = active ? 1f - (1f - _hingeOpen) * (1f - _hingeOpen) : _hingeOpen * _hingeOpen * (3f - 2f * _hingeOpen);
            _hinge.localRotation = Quaternion.Euler(-_hingeOpenDegrees * eased, 0f, 0f);
        }

        private void SetActiveVisual(bool active)
        {
            ShowsActive = active;
            if (_activeVisual != null && _activeVisual.activeSelf != active)
            {
                _activeVisual.SetActive(active);
            }
        }


        // 予告の間は当たる柱の全体に黄色の斜線と警告の記号（予告の始まりに警告音。つららは鳴らさない）、噴いている間は柱の見た目と、
        // 向きへ流れる太い筋。
        private void RenderHazard(Vector3 center, Vector2 half, float time, int tick)
        {
            float strength = PeriodicStrength(tick, out bool warning, out int cycle);
            bool active = strength >= 1f;
            SetActiveVisual(active);
            UpdateHinge(active);
            if (warning && cycle != _warnedCycle)
            {
                _warnedCycle = cycle;
                if (_warningSound)
                {
                    PlayInMatch(SoundId.HazardWarning, 0.75f);
                }
            }
            if (!active && !warning)
            {
                ShowWarning(false);
                SetColor(_ring, 0f);
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            _core.HazardColumn(cycle, CurrentSeed(), out float minX, out float maxX);
            ShownColumn = new Vector2(minX, maxX);
            float columnCenter = (minX + maxX) * 0.5f;
            var columnHalf = new Vector2((maxX - minX) * 0.5f, half.y);
            var column = new Vector3(columnCenter, center.y, 0f);
            PlaceOnColumn(_activeVisual, columnCenter, maxX - minX);
            if (warning)
            {
                WarnWholeZone(column, columnHalf);
            }
            ShowWarning(warning);
            Box(_ring, column, columnHalf, 1f, warning ? 0f : 0.9f);
            if (_look == ZoneLook.Flame || _look == ZoneLook.Lava || _look == ZoneLook.Lightning || _look == ZoneLook.Icicle
                || _look == ZoneLook.Chestnut || _look == ZoneLook.Plasma || _look == ZoneLook.MagmaRock || _look == ZoneLook.Laser)
            {
                // 炎・溶岩・雷・つらら・プラズマ球・転がる噴石は見た目の物体（_activeVisual・LightningStrikeView・IcicleFallView・
                // PlasmaGlobeView・RollingBombView・LaserGridView）で見せる。線の枠と流れる印は出さない（予告の斜線と記号だけ）。
                SetColor(_ring, 0f);
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            // 上向きなら下から上へ（溶岩流）、下向きなら上から下へ（つらら）流れる。
            Vector2 flow = _direction;
            float height = half.y * 2f;
            for (int i = 0; i < _marks.Count; i++)
            {
                float u = (i + 0.5f) / _marks.Count;
                float phase = Mathf.Repeat(time * 2.2f + i * 0.37f, 1f);
                float x = minX + u * (maxX - minX);
                float y = flow.y >= 0f ? center.y - half.y + phase * height : center.y + half.y - phase * height;
                var from = new Vector2(x, y);
                Vector2 to = from + flow * Mathf.Min(2.4f, half.y * 0.4f);
                _marks[i].SetPosition(0, ToWorld(new Vector2(from.x, Mathf.Clamp(from.y, center.y - half.y, center.y + half.y))));
                _marks[i].SetPosition(1, ToWorld(new Vector2(to.x, Mathf.Clamp(to.y, center.y - half.y, center.y + half.y))));
                SetColor(_marks[i], active ? Fade(phase) : 0f);
            }
        }

        // 柱の見た目（幅 1 の板として作ってある）を、柱の横の位置と幅に合わせる。
        private void PlaceOnColumn(GameObject visual, float centerX, float width)
        {
            if (visual == null)
            {
                return;
            }
            Transform t = visual.transform;
            Vector3 position = t.position;
            position.x = centerX;
            t.position = position;
            Vector3 scale = t.localScale;
            scale.x = width;
            t.localScale = scale;
        }

        // 予告の間は、凍る所（影にならない所）だけに黄色の斜線と警告の記号（安全な所には出さない。ユーザーの要望、2026-10-20）。
        // 吹いている間は白い幕と、向きへ流れる雪の筋。
        private void RenderBlizzard(Vector3 center, Vector2 half, float time, int tick)
        {
            float strength = PeriodicStrength(tick, out bool warning, out int cycle);
            bool active = strength >= 1f;
            SetActiveVisual(active);
            UpdateAlarm(tick, warning, cycle);
            if (warning)
            {
                ComputeExposedAreas();
                _warningAreas.Clear();
                _warningAreas.AddRange(_exposedAreas);
                _warningIcons.Clear();
                _warningIcons.AddRange(_exposedIcons);
            }
            ShowWarning(warning);
            // 吹雪の雪と白いもやは粒で見せる（2026-11-20 の方針。枠と雪の線は出さない。凍る所の予告の斜線と記号はそのまま）。
            Box(_ring, center, half, 1f, 0f);
            foreach (LineRenderer line in _marks)
            {
                SetColor(line, 0f);
            }
        }

        // 画面の上の予告の帯の残り秒と、予告の始まりのサイレン（吹雪と、帯の文を決めたギミック。周期ごとに 1 回）。
        private void UpdateAlarm(int tick, bool warning, int cycle)
        {
            _alarmCountdown = 0;
            if (!warning || string.IsNullOrEmpty(AlarmText))
            {
                return;
            }
            _core.Cycle(tick, CurrentSeed(), out _, out _, out int next);
            _alarmCountdown = Mathf.Max(1, Mathf.CeilToInt((next - tick) / (float)SimTime.TicksPerSecond));
            if (cycle != _warnedCycle)
            {
                _warnedCycle = cycle;
                if (_warningSound)
                {
                    PlayInMatch(SoundId.BlizzardWarning, 0.8f);
                }
            }
        }

        /// <summary>画面の上の予告の帯に出している残り秒（出していなければ 0。テスト用）。</summary>
        public int AlarmCountdown => _alarmCountdown;

        /// <summary>吹雪の範囲を区切る升目の大きさ（m）と、警告の記号を置く間隔（m）。</summary>
        private const float ExposureCell = 1f;
        private const float ExposureIconSpacing = 16f;

        // 吹雪で凍る所（範囲の中で、地形の中でなく、風上に地形がない所。StageZones.Sheltered と同じ決め方）を、横に続く升目を
        // まとめた長方形にする（1 回だけ。地形はシーンの箱から作る）。
        private void ComputeExposedAreas()
        {
            if (_exposedAreas != null)
            {
                return;
            }
            _exposedAreas = new List<Rect>();
            _exposedIcons = new List<Vector2>();
            var errors = new List<string>();
            BoxTerrain terrain = SceneTerrainBuilder.Build(1 << 0, errors);
            var halfCell = new System.Numerics.Vector3(ExposureCell * 0.5f, ExposureCell * 0.5f, 0.5f);
            float limit = _core.Limit > 0f ? _core.Limit : StageZones.BlizzardShelterDistance;
            int columns = Mathf.Max(1, Mathf.FloorToInt((_core.MaxX - _core.MinX) / ExposureCell));
            int rows = Mathf.Max(1, Mathf.FloorToInt((_core.MaxY - _core.MinY) / ExposureCell));
            int iconStep = Mathf.Max(1, Mathf.RoundToInt(ExposureIconSpacing / ExposureCell));
            for (int row = 0; row < rows; row++)
            {
                float y = _core.MinY + (row + 0.5f) * ExposureCell;
                int runStart = -1;
                for (int column = 0; column <= columns; column++)
                {
                    bool exposed = false;
                    if (column < columns)
                    {
                        var point = new System.Numerics.Vector3(_core.MinX + (column + 0.5f) * ExposureCell, y, 0f);
                        exposed = !terrain.IsOverlapping(point, halfCell) && !StageZones.Sheltered(point, _core.Direction, terrain, limit);
                        if (exposed && row % iconStep == iconStep / 2 && column % iconStep == iconStep / 2)
                        {
                            _exposedIcons.Add(new Vector2(point.X, point.Y));
                        }
                    }
                    if (exposed && runStart < 0)
                    {
                        runStart = column;
                    }
                    else if (!exposed && runStart >= 0)
                    {
                        _exposedAreas.Add(new Rect(_core.MinX + runStart * ExposureCell, y - ExposureCell * 0.5f,
                            (column - runStart) * ExposureCell, ExposureCell));
                        runStart = -1;
                    }
                }
            }
            foreach (string error in errors)
            {
                Debug.LogWarning($"{name}: 吹雪の予告の範囲を作るときに除いた地形: {error}", this);
            }
        }

        /// <summary>吹雪で凍る所の長方形（テスト用。まだなければ作る）。</summary>
        public IReadOnlyList<Rect> ExposedAreas
        {
            get
            {
                ComputeExposedAreas();
                return _exposedAreas;
            }
        }

        // 吹雪・放流の予告の文字（画面の上）。表示する試合が進んでいる間だけ。
        private void OnGUI()
        {
            if (_zone == null || _alarmCountdown <= 0 || string.IsNullOrEmpty(AlarmText) || !MatchRunning())
            {
                return;
            }
            if (_bannerStyle == null)
            {
                _bannerStyle = GameFonts.Use(new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(Screen.height * 0.04f),
                    fontStyle = FontStyle.Bold,
                });
            }
            string text = string.Format(AlarmText, _alarmCountdown);
            var rect = new Rect(0f, Screen.height * 0.2f, Screen.width, Screen.height * 0.08f);
            Color color = GUI.color;
            // 帯と、文字の左右に警告の記号（予告の表示と同じ黄色。ユーザーの要望、2026-10-20）。
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            float iconSize = rect.height * 0.9f;
            Vector2 textSize = GameFonts.CalcSize(_bannerStyle, new GUIContent(text));
            if (_overlay != null && _overlay.IconTexture != null)
            {
                GUI.color = Color.white;
                float y = rect.y + (rect.height - iconSize) * 0.5f;
                GUI.DrawTexture(new Rect(rect.center.x - textSize.x * 0.5f - iconSize * 1.2f, y, iconSize, iconSize), _overlay.IconTexture);
                GUI.DrawTexture(new Rect(rect.center.x + textSize.x * 0.5f + iconSize * 0.2f, y, iconSize, iconSize), _overlay.IconTexture);
            }
            GUI.color = Blink() ? new Color(1f, 0.88f, 0.1f) : new Color(1f, 0.7f, 0.05f);
            GameFonts.Label(rect, text, _bannerStyle);
            GUI.color = color;
        }

        // 表示する試合があり、ティックが進んでいるか（試合が終わって止まっている間は予告の文字と音を出さない）。
        private bool MatchRunning()
        {
            return _feed != null && _feed.CharacterCount > 0 && Time.unscaledTime - _lastTickChangedAt < 0.5f;
        }

        // 試合の中でだけ音を鳴らす（メニューの背景では鳴らさない）。
        private void PlayInMatch(SoundId id, float volume)
        {
            if (!MatchRunning())
            {
                return;
            }
            if (_audio == null)
            {
                _audio = FindFirstObjectByType<GameAudio>();
            }
            if (_audio != null)
            {
                _audio.Play(id, volume);
            }
        }

        private int CurrentSeed()
        {
            return _feed != null && _feed.CharacterCount > 0 ? _feed.Rules.Seed : 0;
        }

        // 試合のティック数（表示する試合が見つからなければ、起動からの時間で代わりにする。メニューの背景など）。
        private int CurrentTick()
        {
            if (_feed == null && Time.unscaledTime >= _nextFeedSearch)
            {
                _nextFeedSearch = Time.unscaledTime + 1f;
                foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                {
                    if (behaviour is ISimulationFeed feed)
                    {
                        _feed = feed;
                        break;
                    }
                }
            }
            if (_feed is MonoBehaviour alive && alive == null)
            {
                // 試合のシーンを閉じた。
                _feed = null;
                _audio = null;
            }
            int tick = _feed != null && _feed.CharacterCount > 0 ? _feed.CurrentTick : Mathf.FloorToInt(Time.time * SimTime.TicksPerSecond);
            if (tick != _lastTick)
            {
                _lastTick = tick;
                _lastTickChangedAt = Time.unscaledTime;
            }
            return tick;
        }

        // 表面の線と、横切るきらめき。
        private void RenderIce(Vector3 center, Vector2 half, float time)
        {
            float top = center.y + half.y;
            _ring.SetPosition(0, new Vector3(center.x - half.x, top, 0f));
            _ring.SetPosition(1, new Vector3(center.x + half.x, top, 0f));
            SetColor(_ring, 0.7f);
            for (int i = 0; i < _marks.Count; i++)
            {
                float phase = Mathf.Repeat(time * 0.35f + i * 0.41f, 1f);
                float x = center.x - half.x + phase * half.x * 2f;
                _marks[i].SetPosition(0, new Vector3(x - 0.25f, top - 0.05f, 0f));
                _marks[i].SetPosition(1, new Vector3(x + 0.25f, top + 0.25f, 0f));
                SetColor(_marks[i], Fade(phase));
            }
        }

        // 脈打つ二重の枠と、ゆっくり昇りながら揺れる粒（見やすく。ユーザーの要望、2026-10-19）。
        private void RenderLowGravity(Vector3 center, Vector2 half, float time)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 0.8f);
            Box(_ring, center, half, 1f, 0.6f + 0.3f * pulse);
            Box(_inner, center, new Vector2(Mathf.Max(0.1f, half.x - 0.35f), Mathf.Max(0.1f, half.y - 0.35f)), 1f, 0.25f + 0.25f * (1f - pulse));
            for (int i = 0; i < _marks.Count; i++)
            {
                float u = Mathf.Repeat(i * 0.618f, 1f);
                float phase = Mathf.Repeat(time * 0.12f + i * 0.29f, 1f);
                float x = center.x - half.x + u * half.x * 2f + Mathf.Sin(time + i) * 0.3f;
                float y = center.y - half.y + phase * half.y * 2f;
                _marks[i].SetPosition(0, new Vector3(x, y, 0f));
                _marks[i].SetPosition(1, new Vector3(x, y + 0.14f, 0f));
                SetColor(_marks[i], Fade(phase));
            }
        }

        // 宇宙船の中で光を受けて漂う塵（重さがないので昇りも落ちもせず、換気の流れでゆっくり揺れる。2026-11-21 の方針）。
        private void RenderCabinDust(Vector3 center, Vector2 half)
        {
            float time = Time.time;
            for (int i = 0; i < _marks.Count; i++)
            {
                float u = Mathf.Repeat(i * 0.618f, 1f);
                float v = Mathf.Repeat(i * 0.377f + 0.21f, 1f);
                float x = center.x + (u * 2f - 1f) * half.x * 0.92f + Mathf.Sin(time * 0.21f + i * 1.7f) * 0.6f;
                float y = center.y + (v * 2f - 1f) * half.y * 0.85f + Mathf.Sin(time * 0.17f + i * 2.3f) * 0.4f;
                var p = new Vector3(x, y, 0.4f);
                _marks[i].SetPosition(0, p);
                _marks[i].SetPosition(1, p + new Vector3(0.05f, 0.02f, 0f));
                float twinkle = 0.5f + 0.5f * Mathf.Sin(time * (0.8f + u) + i);
                SetColor(_marks[i], 0.12f + 0.18f * twinkle);
            }
        }

        // 回る輪と、中へ吸い込まれる輪。出口にも小さな輪。
        private void RenderWarp(Vector3 center, Vector2 half, float time)
        {
            Ellipse(_ring, new Vector2(center.x, center.y), half, time * 2f, 1f, 1f);
            for (int i = 0; i < _marks.Count; i++)
            {
                float phase = Mathf.Repeat(time * 0.8f + i / (float)_marks.Count, 1f);
                Ellipse(_marks[i], new Vector2(center.x, center.y), half, -time * 3f, 1f - phase * 0.85f, Fade(phase) * 0.8f);
            }
            float exitPulse = 0.5f + 0.1f * Mathf.Sin(time * Mathf.PI * 2f);
            Ellipse(_exit, _zone.Target, new Vector2(exitPulse, exitPulse), time, 1f, 0.6f);
        }

        // 楕円（少しゆがませて、回って見えるようにする）。
        private void Ellipse(LineRenderer line, Vector2 center, Vector2 half, float rotation, float scale, float alpha)
        {
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i / (float)RingSegments * Mathf.PI * 2f;
                float wobble = 1f + 0.08f * Mathf.Sin(angle * 3f + rotation);
                line.SetPosition(i, new Vector3(center.x + Mathf.Cos(angle) * half.x * scale * wobble,
                    center.y + Mathf.Sin(angle) * half.y * scale * wobble, 0f));
            }
            SetColor(line, alpha);
        }

        // 範囲の枠（scale 倍の大きさ）。
        private void Box(LineRenderer line, Vector3 center, Vector2 half, float scale, float alpha)
        {
            float x = half.x * scale;
            float y = half.y * scale;
            line.SetPosition(0, new Vector3(center.x - x, center.y - y, 0f));
            line.SetPosition(1, new Vector3(center.x + x, center.y - y, 0f));
            line.SetPosition(2, new Vector3(center.x + x, center.y + y, 0f));
            line.SetPosition(3, new Vector3(center.x - x, center.y + y, 0f));
            SetColor(line, alpha);
        }

        // 台の上から向きへ、3つの「^」が流れて消える。
        private void RenderPad(Vector3 center, Vector2 half, float time)
        {
            Vector2 side = new Vector2(_direction.y, -_direction.x);
            float width = Mathf.Min(half.x * 0.8f, 0.9f);
            Vector2 baseCenter = new Vector2(center.x, center.y - half.y);
            for (int i = 0; i < _marks.Count; i++)
            {
                float phase = Mathf.Repeat(time + i / (float)_marks.Count, 1f);
                Vector2 tip = baseCenter + _direction * (0.5f + phase * 2.2f);
                Chevron(_marks[i], tip, _direction, side, width, 0.45f, Fade(phase));
            }
        }

        // 下から上へ流れる筋（間隔をずらして並べる）。
        private void RenderUpdraft(Vector3 center, Vector2 half, float time)
        {
            if (_look == ZoneLook.DustDevil)
            {
                // つむじ風は回りながら昇る塵の粒で見せる（筋は出さない）。
                foreach (LineRenderer line in _marks)
                {
                    SetColor(line, 0f);
                }
                return;
            }
            RenderDraft(center, half, time);
        }

        // いつも吹いている縦の風（上昇気流と、上下向きの周期のない風）か。同じ見た目にする。
        private bool IsSteadyDraft => _zone.Kind == StageZoneKind.Updraft
            || (_zone.Kind == StageZoneKind.Gust && _core.Period <= 0 && _look != ZoneLook.Flow && _look != ZoneLook.Steam
                && _look != ZoneLook.Pneumatic && Mathf.Abs(_direction.y) > Mathf.Abs(_direction.x));

        // 縦の風の筋（幅 0.8m ごとの列、2〜8 列。1 列に 2 本）。
        private void CreateDraftStreaks()
        {
            if (!_windLines)
            {
                return;
            }
            int streaks = Mathf.Clamp(Mathf.RoundToInt(_zone.Size.x / 0.8f), 2, 8);
            for (int i = 0; i < streaks * 2; i++)
            {
                _marks.Add(CreateLine($"Streak{i + 1}", 2, 0.07f));
            }
        }

        // 縦の風: 列ごとに、風の向き（上か下）へ流れる短い筋。上向きと下向きで同じ速さ・本数・長さ・濃さ。
        private void RenderDraft(Vector3 center, Vector2 half, float time)
        {
            int columns = _marks.Count / 2;
            float height = half.y * 2f;
            bool down = _direction.y < 0f;
            for (int i = 0; i < _marks.Count; i++)
            {
                int column = i % columns;
                float x = center.x - half.x + (column + 0.5f) / columns * half.x * 2f;
                float phase = Mathf.Repeat(time * 0.6f + i * 0.37f, 1f);
                float length = Mathf.Min(1.4f, height * 0.25f);
                float y = down ? center.y + half.y - phase * height : center.y - half.y + phase * height;
                float end = down ? Mathf.Max(y - length, center.y - half.y) : Mathf.Min(y + length, center.y + half.y);
                LineRenderer line = _marks[i];
                line.SetPosition(0, new Vector3(x, y, 0f));
                line.SetPosition(1, new Vector3(x, end, 0f));
                SetColor(line, Fade(phase) * 0.6f);
            }
        }

        // 輪（範囲に収まる楕円）と、中心から両方向へ流れる「<」「>」。輪は少し脈打つ。
        private void RenderRing(Vector3 center, Vector2 half, float time)
        {
            float pulse = 1f + 0.06f * Mathf.Sin(time * Mathf.PI * 2f);
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i / (float)RingSegments * Mathf.PI * 2f;
                _ring.SetPosition(i, new Vector3(center.x + Mathf.Cos(angle) * half.x * pulse, center.y + Mathf.Sin(angle) * half.y * pulse, 0f));
            }
            SetColor(_ring, 0.9f);

            Vector2 side = new Vector2(_direction.y, -_direction.x);
            float reach = Mathf.Min(half.x, half.y) * 0.8f;
            for (int i = 0; i < _marks.Count; i++)
            {
                // 偶数番は向きへ、奇数番は逆へ、中心から流れる。
                Vector2 forward = i % 2 == 0 ? _direction : -_direction;
                float phase = Mathf.Repeat(time * 1.5f + (i / 2) * 0.5f, 1f);
                Vector2 tip = new Vector2(center.x, center.y) + forward * Mathf.Lerp(reach * 0.3f, reach, phase);
                Chevron(_marks[i], tip, forward, side, reach * 0.6f, reach * 0.45f, Fade(phase));
            }
        }

        private void Chevron(LineRenderer line, Vector2 tip, Vector2 forward, Vector2 side, float width, float depth, float alpha)
        {
            Vector2 back = tip - forward * depth;
            line.SetPosition(0, ToWorld(back + side * width * 0.5f));
            line.SetPosition(1, ToWorld(tip));
            line.SetPosition(2, ToWorld(back - side * width * 0.5f));
            SetColor(line, alpha);
        }

        private void SetColor(LineRenderer line, float alpha)
        {
            Color color = _color;
            color.a *= Mathf.Clamp01(alpha);
            line.startColor = line.endColor = color;
        }

        // 流れ始めと終わりで薄くする。
        private static float Fade(float phase)
        {
            return Mathf.Clamp01(Mathf.Min(phase * 4f, (1f - phase) * 3f));
        }

        private static Vector3 ToWorld(Vector2 point, float z)
        {
            return new Vector3(point.x, point.y, z);
        }

        private static Vector3 ToWorld(Vector2 point)
        {
            return new Vector3(point.x, point.y, 0f);
        }
    }
}
