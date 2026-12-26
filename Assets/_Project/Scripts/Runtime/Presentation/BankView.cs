using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 拠点（バンク。docs/12_match_plan.md T4-7）の表示。状態を読むだけで、書き換えない。場所はティック数とルールから求める
    /// （BankRules.SpotAt）。
    /// - 今の拠点: 脈打つ輪（確定に使う円と同じ半径）、回る弧、上へ伸びる光の柱、「BANK」の文字。
    /// - 予告（移る 10 秒前から）: 次の地点に点滅する輪と「NEXT n」、今の拠点に「MOVE n」。予告が始まった瞬間に、呼び鈴の音を
    ///   鳴らす（ユーザーの要望、2026-10-14）。画面のお知らせ（タイマーの下の「BANK MOVES」の札）は NoticeHud。
    /// - 画面の外にあるときは、画面の端の矢印と誘導表示の札（GuidePlate。左に拠点の絵、右に「BANK」。縁は水色）で場所を示す
    ///   （予告中は次の地点も「NEXT」の札で）。
    /// - だれかが確定したら、その人からコインが輪へ飛び込み、最後の 1 枚で輪が弾けて「+n BANKED」が叩きつけられる（CoinAct。docs/15 6.80）。
    ///   輪は、その瞬間にその人の色で光る（確定した数を前のフレームと比べる）。
    /// - 拠点が出た・移ったときは、輪が真ん中から弾んで開き、光の柱が伸びる（AppearSeconds。ユーザーの要望、2026-11-02）。
    /// - 誘導表示の札は、予告中の「NEXT」だけを 1 秒ごとに光らせる（EdgeGuideLayer の pulse。移り終わったら止める）。
    /// - U-6（docs/23 T10-17）: この PC で操作している人が 1 人のとき（トレーニング・シングル・ネットワーク対戦）、拠点の札を 2 行にして、
    ///   拠点の輪の縁までの距離（「42m」）と、コインを持っていれば今の所持を全部確定したら何位か（「→2ND」。上がるなら緑、首位になるなら
    ///   金色）を出す（ScoreboardHud.RankIfBanked。チーム対戦はチームの合計）。予告中の次の地点の札にも距離。拠点が画面の中のときは、
    ///   「BANK」の下に順位だけを出す（距離は見れば分かる）。ミッションサバイバル・タイムアタックでは順位を出さない。
    /// 線の動きは Time.time で決める（巻き戻しとは関係ない）。
    /// </summary>
    public sealed class BankView : MonoBehaviour
    {
        private const int RingSegments = 56;
        private const int SweepSegments = 14;

        /// <summary>拠点が出た・移ったときに現れる秒数。</summary>
        public const float AppearSeconds = 0.6f;

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [SerializeField] private LineRenderer _ring;
        [SerializeField] private LineRenderer _sweep;
        [SerializeField] private LineRenderer _beam;
        [SerializeField] private LineRenderer _next;
        [Tooltip("予告の音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("画面の外のときの誘導表示（矢印と札）を描く層")]
        [SerializeField] private EdgeGuideLayer _guides;
        [Tooltip("拠点の色（輪、誘導表示の札の縁と斜めの線。水色）")]
        [SerializeField] private Color _color = new Color(0.35f, 0.85f, 1f);
        [Tooltip("予告が始まってから、これだけ遅れて表示を始めたときは音を鳴らさない（ティック。途中から見始めたとき）")]
        [SerializeField] private int _noticeSoundWindowTicks = 30;
        [Tooltip("光の柱の高さ（m）")]
        [SerializeField] private float _beamHeight = 9f;
        [Tooltip("遠くからも見える高い光の柱（D-97 の V12。板。なくてもよい）と、予告中の次の地点の柱")]
        [SerializeField] private Renderer _pillar;
        [SerializeField] private Renderer _nextPillar;
        [Tooltip("高い光の柱の高さと幅（m）")]
        [SerializeField] private Vector2 _pillarSize = new Vector2(3.4f, 70f);
        [SerializeField] private float _flashSeconds = 0.5f;
        [Tooltip("U-6: 今確定したら首位になるときの色と、順位が上がるときの色")]
        [SerializeField] private Color _leadColor = new Color(1f, 0.82f, 0.25f);
        [SerializeField] private Color _riseColor = new Color(0.36f, 1f, 0.55f);

        private readonly List<Popup> _popups = new List<Popup>();

        // 輪の上の字（0 が今の拠点、1 が次）。
        private readonly HeadLabels.Sign[] _marks = { new HeadLabels.Sign(), new HeadLabels.Sign() };
        private readonly CoinAct _act = new CoinAct();
        private System.Action<ShapeBrush, float> _paint;
        private ActLayer _layer;
        private int _bankings;
        private int[] _shownBanked = new int[0];
        private int[] _shownChainCoins = new int[0];
        private ISimulationFeed _feed;
        private Texture2D _bankIcon;
        private GUIStyle _label;
        private GUIStyle _small;
        private ILocalAimSource _local;
        private CharacterState[] _states = new CharacterState[0];
        private string _bankSub;
        private string _nextSub;
        private string _rankLine;
        private Color _rankColor = Color.white;
        private float _flashStartedAt = float.NegativeInfinity;
        private Color _flashColor = Color.white;
        private Vector3 _bankCenter;
        private Vector3 _nextCenter;
        private float _radius;
        private int _secondsUntilMove;
        private bool _nextOffscreen;
        private int _shownSpot = -1;
        private float _appearedAt = float.NegativeInfinity;
        private MaterialPropertyBlock _pillarBlock;
        private static readonly int PillarColorId = Shader.PropertyToID("_Color");
        private static readonly int PillarStrengthId = Shader.PropertyToID("_Strength");

        /// <summary>今の拠点の地点の番号（なければ -1）と、予告している次の地点の番号（予告していなければ -1）。テスト用。</summary>
        public int CurrentSpot { get; private set; } = -1;
        public int NextSpot { get; private set; } = -1;

        /// <summary>高い光の柱の濃さ（0 = 出していない）。テスト用。</summary>
        public float PillarStrength { get; private set; }

        /// <summary>今の拠点が画面の外か（端に矢印を出しているか）。テスト用。</summary>
        public bool BankOffscreen { get; private set; }


        /// <summary>予告が始まった回数（テスト用）。</summary>
        public int NoticeCount { get; private set; }

        /// <summary>拠点が出た・移った回数と、現れている途中か（テスト用）。</summary>
        public int AppearCount { get; private set; }
        public bool Appearing => Time.time - _appearedAt < AppearSeconds;

        /// <summary>
        /// U-6: この PC で操作している 1 人から、今の拠点・次の拠点の輪の縁までの距離（m。出していなければ -1）と、今の所持を確定したら
        /// 何位か・今の順位（出していなければ 0）。拠点の札の 2 行目（テスト用）。
        /// </summary>
        public int BankDistance { get; private set; } = -1;
        public int NextDistance { get; private set; } = -1;
        public int ProjectedRank { get; private set; }
        public int CurrentRank { get; private set; }
        public string BankGuideSub => _rankLine != null ? $"{_bankSub} {_rankLine}" : _bankSub;

        /// <summary>from から、中心 center・半径 radius の輪の縁までの距離（m。中なら 0。四捨五入）。</summary>
        public static int DistanceToRing(Vector2 from, Vector2 center, float radius)
        {
            return Mathf.RoundToInt(Mathf.Max(0f, Vector2.Distance(from, center) - radius));
        }

        /// <summary>出している「+n BANKED」の演出（CoinAct）の数と、最後に確定した枚数（テスト用）。</summary>
        public int PopupCount => _popups.Count;
        public int LastBankedAmount { get; private set; }

        /// <summary>最後に確定したときに受け取った、コインの連鎖のボーナス（S-3。なければ 0。テスト用）。</summary>
        public int LastChainBonus { get; private set; }

        // 確定の演出 1 つ。
        private struct Popup
        {
            // 確定した人の場所と、そのときの拠点の輪の真ん中。
            public Vector3 Position;
            public Vector3 Ring;
            public int Amount;
            public int ChainBonus;
            public int Seed;
            public Color Color;
            public float StartedAt;
        }

        private AppearSignal _signal;

        /// <summary>拠点が移る前後の演出（テスト用）。</summary>
        public AppearSignal Signal => _signal;

        private void Awake()
        {
            _signal = new AppearSignal(this);
            _feed = _source as ISimulationFeed;
            _local = _source as ILocalAimSource;
            if (_feed == null || _camera == null || _ring == null || _sweep == null || _beam == null || _next == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）、カメラ、線のどれかが設定されていません", this);
                enabled = false;
                return;
            }
            _ring.positionCount = RingSegments;
            _ring.loop = true;
            _next.positionCount = RingSegments;
            _next.loop = true;
            _sweep.positionCount = SweepSegments;
            _beam.positionCount = 2;
            _bankIcon = GuideIcons.Bank(64, _color);
            _paint = PaintBankings;
            if (_guides == null)
            {
                Debug.LogError($"{name}: 誘導表示の層（EdgeGuideLayer）が設定されていません。画面の外の拠点を示せません", this);
            }
        }

        private void OnDestroy()
        {
            if (_bankIcon != null)
            {
                Destroy(_bankIcon);
            }
        }

        private void Update()
        {
            DetectBanking();
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                if (Time.time - _popups[i].StartedAt >= CoinAct.BankSeconds)
                {
                    _popups.RemoveAt(i);
                }
            }
            if (_popups.Count > 0 && HudFade.Revealed)
            {
                if (_layer == null)
                {
                    _layer = ActLayer.Create(this, "Banking", ActOrder.Banking);
                }
                _layer.Draw(_paint);
            }

            IReadOnlyList<BankSpot> spots = _feed.BankSpots;
            MatchRules rules = _feed.Rules;
            if (rules == null || spots == null || spots.Count == 0)
            {
                CurrentSpot = -1;
                NextSpot = -1;
                BankOffscreen = false;
                ClearGuideInfo();
                SetVisible(false, false);
                return;
            }
            int tick = _feed.CurrentTick;
            CurrentSpot = BankRules.SpotAt(rules, spots.Count, tick);
            if (CurrentSpot != _shownSpot)
            {
                // 出た・移った（試合の始まりも）。前の場所の輪は、縮んで消える。
                if (_shownSpot >= 0 && _shownSpot < spots.Count)
                {
                    _signal.Leave(ToWorld(spots[_shownSpot].Position));
                }
                _shownSpot = CurrentSpot;
                _appearedAt = Time.time;
                AppearCount++;
            }
            int next = BankRules.NextSpotAt(rules, spots.Count, tick, out int ticksUntilMove);
            int previousNext = NextSpot;
            NextSpot = next >= 0 && ticksUntilMove <= rules.BankNoticeTicks ? next : -1;
            if (NextSpot >= 0 && previousNext < 0)
            {
                // 予告が始まった（巻き戻しではティックは戻らないので、1 回の予告で 1 回だけ）。
                NoticeCount++;
                if (_audio != null && rules.BankNoticeTicks - ticksUntilMove <= _noticeSoundWindowTicks)
                {
                    _audio.Play(SoundId.BankNotice);
                }
            }
            _secondsUntilMove = Mathf.CeilToInt(ticksUntilMove / (float)SimTime.TicksPerSecond);
            _radius = rules.BankRadius;
            _bankCenter = ToWorld(spots[CurrentSpot].Position);
            SetVisible(true, NextSpot >= 0);

            float time = Time.time;
            float flash = time < _flashStartedAt ? 0f : Mathf.Clamp01(1f - (time - _flashStartedAt) / _flashSeconds);
            Color ringColor = Color.Lerp(_color, _flashColor, flash);
            // 出た・移ったときは、輪が真ん中から弾んで開き、白く光り、光の柱が伸びる。その前後の演出は AppearSignal（移る 3 秒前から次の地点に出す）。
            float appear = Mathf.Clamp01((time - _appearedAt) / AppearSeconds);
            float eased = 1f - (1f - appear) * (1f - appear) * (1f - appear);
            ringColor = Color.Lerp(Color.white, ringColor, appear);
            // 曲の拍ごとに、輪が少し広がって戻り、柱が明るくなる。
            float beat = MusicClock.Find().Pulse(3.5f);
            float pulse = (0.97f + 0.09f * beat + 0.15f * flash) * Mathf.LerpUnclamped(0.2f, 1f, UiEase.OutBack(appear, 2f));
            DrawRing(_ring, _bankCenter, _radius * pulse, ringColor, 0.95f * eased);

            // 輪の内側を回る弧。
            float start = time * 2.2f;
            for (int i = 0; i < SweepSegments; i++)
            {
                float angle = start + i / (float)(SweepSegments - 1) * Mathf.PI * 0.6f;
                _sweep.SetPosition(i, _bankCenter + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * _radius * 0.78f);
            }
            SetGradient(_sweep, ringColor, 0f, 0.8f * eased);

            // 上へ伸びて薄くなる光の柱。
            _beam.SetPosition(0, _bankCenter + new Vector3(0f, -_radius * 0.6f, 0f));
            _beam.SetPosition(1, _bankCenter + new Vector3(0f, _beamHeight * eased, 0f));
            SetGradient(_beam, ringColor, (0.35f + 0.25f * flash + 0.4f * (1f - appear)) * eased, 0f);
            // 遠くからも見える高い光の柱（V12。行き先を光で示す）。出た・移ったときと確定したときは強く。
            PillarStrength = (0.5f + 0.12f * beat + 0.35f * flash + 0.6f * (1f - appear)) * eased;
            PlacePillar(_pillar, _bankCenter, ringColor, PillarStrength);

            bool moving = NextSpot >= 0;
            _signal.Show(_camera, ToWorld(spots[moving ? NextSpot : CurrentSpot].Position), _radius,
                moving ? -ticksUntilMove : Mathf.RoundToInt((time - _appearedAt) * SimTime.TicksPerSecond), moving ? NextSpot : CurrentSpot, _color, false, _audio);
            if (moving)
            {
                _nextCenter = ToWorld(spots[NextSpot].Position);
                // 現れる前の演出が始まったら、輪は枠に譲る。
                float blink = _signal.Running ? 0.25f : 0.3f + 0.55f * beat;
                DrawRing(_next, _nextCenter, _radius, _color, blink);
                // 次の地点の柱は、輪と一緒に拍ごとに点滅する（予告）。
                PlacePillar(_nextPillar, _nextCenter, _color, 0.22f + 0.5f * beat);
            }

            // 画面の外なら、誘導表示の札（左に拠点の絵、右に「BANK」。予告中は次の地点も「NEXT」で）。
            // 拠点が移ったとき（札が離れた所に出る）と、予告が出たときは、札を軽く目立たせる（EdgeGuideLayer の announce）。
            // 1 秒ごとに光らせるのは、移る前の予告（NEXT）の間だけ。移り終わったら止める（移った後の BANK は、出てきたときに 1 回だけ光る。
            // ユーザーの指摘、2026-11-02）。
            // U-6: 2 行目に距離と、確定したら何位か。
            UpdateGuideInfo(rules);
            BankOffscreen = _guides != null && _guides.Add(_bankCenter, _color, _bankIcon, "BANK", announce: "bank",
                sub: _bankSub, accent: _rankLine, accentColor: _rankColor);
            _nextOffscreen = NextSpot >= 0 && _guides != null && _guides.Add(_nextCenter, _color, _bankIcon, "NEXT", 0.7f, announce: "next", pulse: true,
                sub: _nextSub);
        }

        private void ClearGuideInfo()
        {
            BankDistance = -1;
            NextDistance = -1;
            ProjectedRank = 0;
            CurrentRank = 0;
            _bankSub = null;
            _nextSub = null;
            _rankLine = null;
        }

        // U-6: この PC で操作している人がちょうど 1 人なら、その人から拠点までの距離と、今の所持を確定したら何位か。
        private void UpdateGuideInfo(MatchRules rules)
        {
            ClearGuideInfo();
            int me = SingleLocal();
            if (me < 0)
            {
                return;
            }
            CharacterState state = _feed.GetState(me);
            CombatState combat = state.Combat;
            if (combat.IsWaitingToRespawn || combat.IsAway || combat.HasLeft || combat.Eliminated)
            {
                return;
            }
            var at = new Vector2(state.Position.X, state.Position.Y);
            BankDistance = DistanceToRing(at, _bankCenter, _radius);
            _bankSub = $"{BankDistance}m";
            if (NextSpot >= 0)
            {
                NextDistance = DistanceToRing(at, _nextCenter, _radius);
                _nextSub = $"{NextDistance}m";
            }
            int count = _feed.CharacterCount;
            if (rules.IsMissions || rules.IsTimeAttack || state.Coins.Held <= 0 || count < 2)
            {
                return;
            }
            if (_states.Length != count)
            {
                _states = new CharacterState[count];
            }
            for (int i = 0; i < count; i++)
            {
                _states[i] = _feed.GetState(i);
            }
            CurrentRank = ScoreboardHud.RankOf(_states, me, rules);
            // 連鎖が続いていれば、拠点で受け取るボーナス（S-3。BankRules）も足した順位。
            ProjectedRank = ScoreboardHud.RankIfBanked(_states, me, rules, FieldCoinRules.ChainBonusOf(state, rules, _feed.CurrentTick));
            _rankColor = ProjectedRank == 1 && CurrentRank > 1 ? _leadColor
                : ProjectedRank < CurrentRank ? _riseColor
                : new Color(0.85f, 0.88f, 0.95f);
            _rankLine = "→" + SkillHud.RankText(ProjectedRank);
        }

        // この PC で操作している人（ILocalAimSource.TryPeekAim）がちょうど 1 人ならその番号（いない・何人もいるなら -1）。
        private int SingleLocal()
        {
            if (_local == null)
            {
                return -1;
            }
            int found = -1;
            for (int i = 0; i < _feed.CharacterCount; i++)
            {
                if (!_local.TryPeekAim(i, out _))
                {
                    continue;
                }
                if (found >= 0)
                {
                    return -1;
                }
                found = i;
            }
            return found;
        }

        // 確定した数が増えた人を探し、「+n BANKED」を出して輪を光らせる（巻き戻しで減ったときは何も出さない）。
        private void DetectBanking()
        {
            int count = _feed.CharacterCount;
            if (_shownBanked.Length != count)
            {
                _shownBanked = new int[count];
                _shownChainCoins = new int[count];
                for (int i = 0; i < count; i++)
                {
                    _shownBanked[i] = _feed.GetState(i).Coins.Banked;
                    _shownChainCoins[i] = _feed.StatsOf(i).ChainCoins;
                }
                return;
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                int banked = state.Coins.Banked;
                int chainCoins = _feed.StatsOf(i).ChainCoins;
                if (banked > _shownBanked[i])
                {
                    LastBankedAmount = banked - _shownBanked[i];
                    LastChainBonus = Mathf.Max(0, chainCoins - _shownChainCoins[i]);
                    _flashColor = _feed.ColorOf(i);
                    // 輪が光るのは、最後のコインが飛び込む瞬間（音の山）。
                    _flashStartedAt = Time.time + CoinAct.Bank;
                    var from = new Vector3(state.Position.X, state.Position.Y, 0f);
                    _popups.Add(new Popup
                    {
                        Position = from,
                        // 拠点がまだ出ていない・離れた所で確定した（バンクハイスト）ときは、その人の所で。
                        Ring = CurrentSpot >= 0 && Vector2.Distance(from, _bankCenter) < _radius + 4f ? _bankCenter : from,
                        Amount = LastBankedAmount,
                        ChainBonus = LastChainBonus,
                        Seed = _bankings++ * 13 + i,
                        Color = _flashColor,
                        StartedAt = Time.time,
                    });
                }
                _shownBanked[i] = banked;
                _shownChainCoins[i] = chainCoins;
            }
        }

        private void OnGUI()
        {
            // 試合の始まりの演出の間は出さない（演出の後に、ほかの試合中の表示と一緒にフェードインする。HudFade.Reveal。2026-11-18）。
            if (!HudFade.Revealed)
            {
                return;
            }
            if (CurrentSpot < 0)
            {
                return;
            }
            if (_label == null)
            {
                _label = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
                _small = GameFonts.Use(new GUIStyle(_label) { fontSize = 16 });
            }
            Color previous = GUI.color;
            // 確定の演出の間は、同じ所に出る枚数の札にゆずる。
            if (!IsBankingAt(_bankCenter))
            {
                string move = NextSpot >= 0 ? $"MOVE {_secondsUntilMove}" : null;
                // U-6: 画面の中の拠点は、「BANK」の下に確定したら何位かだけ。
                DrawMarker(_bankCenter, BankOffscreen, "BANK", move, _rankLine, 1f, 0);
            }
            if (NextSpot >= 0)
            {
                DrawMarker(_nextCenter, _nextOffscreen, $"NEXT {_secondsUntilMove}", null, null, 0.7f, 1);
            }
            GUI.color = previous;
        }

        // 確定の演出（CoinAct）。拠点の輪の場所と大きさは、今のカメラで画面に写す。
        private void PaintBankings(ShapeBrush b, float width)
        {
            foreach (Popup popup in _popups)
            {
                Vector3 ring = _camera.WorldToScreenPoint(popup.Ring);
                Vector3 from = _camera.WorldToScreenPoint(popup.Position);
                if (ring.z <= 0f || from.z <= 0f)
                {
                    continue;
                }
                Vector2 at = ActLayer.FromScreen(ring);
                float metre = Mathf.Abs(ActLayer.FromScreen(_camera.WorldToScreenPoint(popup.Ring + _camera.transform.up)).y - at.y);
                // 枚数の札は、輪の中に立つ人の番号の札か所持コインの数の上に出す。近くの人の札や、先に出ている言葉（FATAL! など）に重なるなら、
                // さらにその上へ上げる。
                float unit = Screen.height / ShapeGraphic.Height;
                float clear = CoinAct.AmountBottom(_radius * metre, metre, (HeadLabels.TopOf(_camera, popup.Ring) - ring.y) / unit);
                Vector2 plate = CoinAct.AmountBox(metre, popup.Amount, popup.ChainBonus > 0) * unit;
                clear += HeadLabels.RiseOver(this, popup.Seed, new Rect(ring.x - plate.x * 0.5f, Screen.height - ring.y - clear * unit - plate.y, plate.x, plate.y)) / unit;
                // 画面を横切る帯がかかる間は、枚数の札を出さない（帯の下で切れて見えるため。輪の光は出す）。
                bool covered = HudFade.InBand(new Rect(ring.x - plate.x * 0.5f, Screen.height - ring.y - clear * unit - plate.y, plate.x, plate.y));
                // 連鎖のボーナス（S-3。枚数に含まれている）: 連鎖の数 × MatchRules.CoinChainBankBonus。
                int per = Mathf.Max(1, _feed.Rules != null ? _feed.Rules.CoinChainBankBonus : 1);
                int chain = popup.ChainBonus / per;
                _act.PaintBank(b, width, ActLayer.FromScreen(from), at, _radius * metre, metre, Time.time - popup.StartedAt, popup.Amount, popup.Seed, popup.Color,
                    chain, popup.ChainBonus, CoinHud.ChainColor(chain), clear, !covered);
            }
        }

        // この拠点で、確定の演出を出しているか（枚数の札が「BANK」の所に出る）。
        private bool IsBankingAt(Vector3 center)
        {
            foreach (Popup popup in _popups)
            {
                if (popup.Ring == center)
                {
                    return true;
                }
            }
            return false;
        }

        // 画面の中なら輪の上に文字（外のときは EdgeGuideLayer が札を描く）。sub は上の行、rank は下の行。近くの人の番号の札・所持コインに
        // 重なるなら、薄くして消してから、その上に出し直す。頭の上の言葉（FATAL! など）か、画面を横切る帯が重なっている間は、消しておく。mark は輪の番号
        // （0 が今の拠点、1 が次）。
        private void DrawMarker(Vector3 center, bool offscreen, string title, string sub, string rank, float alpha, int mark)
        {
            if (offscreen)
            {
                return;
            }
            if (!ToScreen(center + new Vector3(0f, _radius + 0.7f, 0f), out Vector2 screen) || !ToScreen(center, out Vector2 middle))
            {
                return;
            }
            if (mark == 1)
            {
                // 移る前の枠が出ている間は、枠のすぐ上（枠が閉じるのと一緒に寄る）。
                screen.y = Mathf.Min(screen.y, middle.y - _signal.Reach - _label.fontSize * 0.7f);
            }
            float half = HeadLabels.SizeOf(sub != null && sub.Length > title.Length ? sub : title, _label.fontSize).x * 0.5f;
            var box = Rect.MinMaxRect(screen.x - half, screen.y - (sub != null ? 40f : 14f), screen.x + half, screen.y + (rank != null ? 34f : 12f));
            screen.y -= _marks[mark].Place(box);
            float shown = _marks[mark].Shown;
            if (shown <= 0f)
            {
                return;
            }
            Color color = _color;
            color.a = alpha * shown;
            Shadowed(new Rect(screen.x - 90f, screen.y - 16f, 180f, 30f), title, _label, color);
            if (sub != null)
            {
                Shadowed(new Rect(screen.x - 90f, screen.y - 42f, 180f, 26f), sub, _label, color);
            }
            if (rank != null)
            {
                Color line = _rankColor;
                line.a *= shown;
                Shadowed(new Rect(screen.x - 90f, screen.y + 12f, 180f, 24f), rank, _small, line);
            }
        }

        private void SetVisible(bool bank, bool next)
        {
            _ring.enabled = bank;
            _sweep.enabled = bank;
            _beam.enabled = bank;
            _next.enabled = next;
            if (_pillar != null)
            {
                _pillar.enabled = bank;
            }
            if (_nextPillar != null)
            {
                _nextPillar.enabled = next;
            }
            if (!bank)
            {
                PillarStrength = 0f;
            }
        }

        // 高い光の柱の板を、地点の少し下から上へ立て、色と濃さを塗る（材質は分けずに、描くときの値で）。
        private void PlacePillar(Renderer pillar, Vector3 center, Color color, float strength)
        {
            if (pillar == null)
            {
                return;
            }
            if (_pillarBlock == null)
            {
                _pillarBlock = new MaterialPropertyBlock();
            }
            Transform t = pillar.transform;
            t.position = center + new Vector3(0f, _pillarSize.y * 0.5f - _radius * 0.6f, 0.4f);
            t.localScale = new Vector3(_pillarSize.x, _pillarSize.y, 1f);
            pillar.GetPropertyBlock(_pillarBlock);
            _pillarBlock.SetColor(PillarColorId, color * 1.8f);
            _pillarBlock.SetFloat(PillarStrengthId, strength);
            pillar.SetPropertyBlock(_pillarBlock);
        }

        private static void DrawRing(LineRenderer line, Vector3 center, float radius, Color color, float alpha)
        {
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i / (float)RingSegments * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
            color.a = alpha;
            line.startColor = line.endColor = color;
        }

        // 線の始まりから終わりへ、透明度を変える。
        private static void SetGradient(LineRenderer line, Color color, float startAlpha, float endAlpha)
        {
            Color start = color;
            start.a = startAlpha;
            Color end = color;
            end.a = endAlpha;
            line.startColor = start;
            line.endColor = end;
        }

        private bool ToScreen(Vector3 world, out Vector2 screen)
        {
            Vector3 p = _camera.WorldToScreenPoint(world);
            screen = new Vector2(p.x, Screen.height - p.y);
            return p.z > 0f;
        }

        private static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            if (!HudFade.ShowsLabelAt(rect.center))
            {
                return;
            }
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, 0.75f * color.a));
            GameFonts.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
            GUI.color = HudFade.Apply(color);
            GameFonts.Label(rect, text, style);
        }

        private static Vector3 ToWorld(System.Numerics.Vector2 point)
        {
            return new Vector3(point.X, point.Y, 0f);
        }
    }
}
