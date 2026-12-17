using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// ロード中のヒント（docs/23 T10-20。A-8）の表示。試合へ入るゲート（ScreenCurtain）の札の下に、行き先のステージ・自分のキャラクター・
    /// 遊び方に合ったヒントを 1 つ出す（LoadingTips）。扉が閉じ始めるたびに（ScreenCurtain.CloseCount が進むたびに）選び直す。開く途中に
    /// また閉じたとき（入れ物が出たまま）も、前の行き先のヒントを残さない。
    /// - 扉が閉じきってから ShowDelay 秒たっても読み込みが続いているときだけ、左からすべり込む（スマブラ SP と同じく、すぐ済む読み込み
    ///   では出さない。一瞬だけ見えてちらつかない）。開き始めたらすぐ消える。
    /// - ゲートが開くのを待たせない（読み込みの長さもゲームの進みも変えない）。
    /// </summary>
    public sealed class LoadingTipView : MonoBehaviour
    {
        /// <summary>扉が閉じきってからヒントを出し始めるまで（秒）。</summary>
        public const float ShowDelay = 0.15f;

        private const float FadeInSeconds = 0.3f;
        private const float FadeOutSeconds = 0.1f;
        private const float SlideDistance = 48f;

        [SerializeField] private ScreenCurtain _curtain;
        [SerializeField] private CurtainGraphic _bars;
        [SerializeField] private GameFlow _flow;
        [SerializeField] private CharacterRoster _roster;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Image _accent;
        [SerializeField] private Text _tag;
        [SerializeField] private Text _body;

        private float _closedFor;
        private float _alpha;
        private float _shown;
        private Vector2 _home;
        private bool _homeKnown;
        private System.Random _random;
        private int _chosenFor = -1;

        /// <summary>今出しているヒント（出していなければ null。テスト用）。</summary>
        public LoadingTip Current { get; private set; }

        /// <summary>今の濃さ（0〜1。テスト用）。</summary>
        public float Alpha => _alpha;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(ScreenCurtain curtain, CurtainGraphic bars, GameFlow flow, CharacterRoster roster, CanvasGroup group,
            RectTransform panel, Image accent, Text tag, Text body)
        {
            _curtain = curtain;
            _bars = bars;
            _flow = flow;
            _roster = roster;
            _group = group;
            _panel = panel;
            _accent = accent;
            _tag = tag;
            _body = body;
        }

        private void OnEnable()
        {
            if (_panel != null && !_homeKnown)
            {
                _home = _panel.anchoredPosition;
                _homeKnown = true;
            }
            Restart();
        }

        // 新しい行き先へ閉じ始めた: 選び直して、見えない所から出し直す。
        private void Restart()
        {
            _chosenFor = _curtain != null ? _curtain.CloseCount : -1;
            _closedFor = 0f;
            _alpha = 0f;
            _shown = 0f;
            Choose();
            Apply();
        }

        private void Update()
        {
            if (_curtain != null && _curtain.CloseCount != _chosenFor)
            {
                Restart();
            }
            float delta = Time.unscaledDeltaTime;
            bool closed = _curtain != null && _curtain.Closed && _curtain.OpenProgressSeconds <= 0f;
            _closedFor = closed ? _closedFor + delta : 0f;
            bool show = Current != null && closed && _closedFor >= ShowDelay;
            if (show)
            {
                _alpha = Mathf.Min(1f, _alpha + delta / FadeInSeconds);
                _shown += delta;
            }
            else
            {
                _alpha = Mathf.Max(0f, _alpha - delta / FadeOutSeconds);
            }
            Apply();
        }

        // 行き先と遊び方から 1 つ選ぶ（同じものを続けない）。
        private void Choose()
        {
            if (_random == null)
            {
                _random = new System.Random(System.Environment.TickCount);
            }
            GameFlow flow = _flow != null ? _flow : FindFirstObjectByType<GameFlow>();
            TipModes mode = TipModes.Match;
            string character = null;
            string stage = null;
            if (flow != null)
            {
                stage = flow.TargetStage != null ? flow.TargetStage.SceneName : null;
                switch (flow.Target)
                {
                    case GameFlow.FlowScreen.Training:
                        mode = TipModes.Training;
                        character = CharacterName(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0));
                        break;
                    case GameFlow.FlowScreen.Tutorial:
                        mode = TipModes.Tutorial;
                        break;
                    case GameFlow.FlowScreen.Local:
                        mode = flow.LocalTimeAttack ? TipModes.TimeAttack : TipModes.Match;
                        character = flow.LocalPlayers.Count > 0
                            ? CharacterName(flow.LocalPlayers[0].Character)
                            : CharacterName(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0));
                        break;
                    case GameFlow.FlowScreen.OnlineMatch:
                        character = CharacterName(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0));
                        break;
                }
            }
            Current = LoadingTips.Pick(mode, stage, character, LoadingTips.LoadRecent(), _random);
            if (Current == null)
            {
                return;
            }
            LoadingTips.Remember(Current.Key);
            bool japanese = Airerage.Runtime.Settings.Loc.Japanese;
            if (_body != null)
            {
                _body.font = japanese ? GameFonts.JapaneseBold : GameFonts.Japanese;
                LineBreakText.Set(_body, Current.Text(japanese));
            }
            if (_tag != null)
            {
                string subject = !string.IsNullOrEmpty(Current.Character) ? Current.Character
                    : !string.IsNullOrEmpty(Current.Stage) && flow != null && flow.TargetStage != null ? flow.TargetStage.DisplayName
                    : string.Empty;
                _tag.text = string.IsNullOrEmpty(subject) ? "TIP" : $"TIP  //  {subject}";
            }
            Color accent = _bars != null ? _bars.Accent : new Color(0.35f, 0.85f, 1f);
            if (_accent != null)
            {
                _accent.color = accent;
            }
            if (_tag != null)
            {
                _tag.color = Color.Lerp(accent, Color.white, 0.25f);
            }
        }

        private string CharacterName(int index)
        {
            if (_roster == null || _roster.Count == 0)
            {
                return null;
            }
            CharacterConfigAsset asset = _roster.Get(_roster.Clamp(index));
            return asset != null ? asset.DisplayName : null;
        }

        private void Apply()
        {
            if (_group != null)
            {
                _group.alpha = _alpha;
            }
            if (_panel != null && _homeKnown)
            {
                float t = UiEase.OutCubic(Mathf.Clamp01(_shown / FadeInSeconds));
                _panel.anchoredPosition = _home + new Vector2(-SlideDistance * (1f - t), 0f);
            }
        }
    }
}
