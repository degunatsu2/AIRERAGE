using System.Collections;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 試合へ入るときの切り替え（D-99 の T12 ゲート。2026-11-17 のユーザーの決定。前は D-87 の T10 の黒い帯）。いつも読み込む App の
    /// シーンに置く: GameFlow が試合のシーンを読み込む前に Close（行き先のステージの色の扉が左右からぶつかり、錠が回って名前の札が開く。
    /// 0.5 秒）、読み込みが済んだら Open（札が畳まれて扉が左右へ走り、シネマスコープの帯が付いた試合の始まりの演出へそのまま続く）。
    /// 閉じている間は、メニューの選択と決定を止める。
    /// </summary>
    public sealed class ScreenCurtain : MonoBehaviour
    {
        public const float CloseSeconds = GateAct.CloseSeconds;
        public const float OpenSeconds = GateAct.OpenSeconds;

        // 1 フレームで進める時間の上限（秒）。読み込み直後の重いフレーム（1 秒以上かかることがある）で、開く演出を一度に使い切らない
        // （2026-11-18 の指摘: 閉じた後、開く演出が省略されて始まる）。
        private const float MaxStep = 0.05f;

        // 開き始める前に待つ、落ち着いたフレーム（この秒数より短いフレーム）の数と、待つ長さの上限（秒。実時間）。
        private const float SettledFrameSeconds = 0.1f;
        private const int SettledFrames = 2;
        private const float MaxSettleSeconds = 1.5f;

        // 開ききった後に、試合中の表示（OnGUI。ゲートの手前に出てしまうので、覆っている間は隠す）が出てくるまでの秒数。
        private const float HudFadeSeconds = 0.2f;

        [SerializeField] private GameObject _root;
        [SerializeField] private CurtainGraphic _bars;
        [SerializeField] private Text _label;
        [SerializeField] private Text _sub;

        private float _closeTime;
        private float _openTime;
        private bool _opening;
        private int _settledFrames;
        private float _settleWaited;
        private bool _navHeld;
        private float _cover;

        /// <summary>帯が閉じきっているか。</summary>
        public bool Closed { get; private set; }

        /// <summary>帯を出しているか（閉じる途中・閉じている・開く途中）。</summary>
        public bool Showing => _root != null && _root.activeSelf;

        /// <summary>閉じ始めた回数（閉じるたびに 1 増える）。開く途中にまた閉じても、新しい行き先として数える（ロード中のヒントが選び直す）。</summary>
        public int CloseCount { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(GameObject root, CurtainGraphic bars, Text label, Text sub = null)
        {
            _root = root;
            _bars = bars;
            _label = label;
            _sub = sub;
        }

        /// <summary>札の名前（テスト用）。</summary>
        public string Label => _label != null ? _label.text : string.Empty;

        private void Awake()
        {
            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        private void OnDisable()
        {
            ReleaseNavigation();
            SetCover(0f);
        }

        private void SetCover(float cover)
        {
            if (cover != _cover)
            {
                _cover = cover;
                HudFade.SetCover(cover);
            }
        }

        /// <summary>扉を閉じる（閉じきるまで待つコルーチン）。label は札に出す行き先の名前。</summary>
        public IEnumerator Close(string label)
        {
            return Close(label, string.Empty, new Color(0.35f, 0.85f, 1f));
        }

        /// <summary>扉を閉じる（閉じきるまで待つコルーチン）。label と sub は札の名前と日本語の名前、color は行き先のステージの色。</summary>
        public IEnumerator Close(string label, string sub, Color color)
        {
            if (_root == null || _bars == null)
            {
                yield break;
            }
            _bars.SetStageColor(color);
            bool drawn = _bars.SetName(label);
            if (_label != null)
            {
                // 英字の名前は、扉と一緒に図形で描く（1 文字ずつ立ち上がる）。描けない名前だけ、この文字で出す。
                _label.text = label ?? string.Empty;
                _label.enabled = !drawn;
            }
            if (_sub != null)
            {
                _sub.text = sub ?? string.Empty;
            }
            CloseCount++;
            _root.SetActive(true);
            // 扉が走ってきて、合わさる瞬間（0.32 秒）にぶつかり、札が噛む音（docs/18 4.22）。
            UiSounds.Find().Play(SoundId.UiGateClose);
            _closeTime = 0f;
            _opening = false;
            Closed = false;
            HoldNavigation();
            Animate();
            while (_closeTime < CloseSeconds)
            {
                yield return null;
            }
            Closed = true;
            Animate();
        }

        /// <summary>帯を開く（閉じていなければ何もしない）。</summary>
        public void Open()
        {
            if (_root == null || !_root.activeSelf)
            {
                return;
            }
            _openTime = 0f;
            _settledFrames = 0;
            _settleWaited = 0f;
            _opening = true;
        }

        /// <summary>開く演出が進んだ時間（秒。テスト用）。</summary>
        public float OpenProgressSeconds => _opening ? _openTime : 0f;

        private void Update()
        {
            if (_root != null && _root.activeSelf)
            {
                Step(Time.unscaledDeltaTime);
                Animate();
            }
            bool covering = Showing && (Closed || _opening);
            SetCover(covering ? 1f : Mathf.MoveTowards(_cover, 0f, Mathf.Min(Time.unscaledDeltaTime, MaxStep) / HudFadeSeconds));
        }

        // 演出の時間を進める。重いフレームでも MaxStep までしか進めない。開くときは、読み込み直後の詰まったフレームが落ち着くまで
        // 待ってから進める（試合のシーンの最初の数フレームは重い）。
        private void Step(float delta)
        {
            float step = Mathf.Min(Mathf.Max(0f, delta), MaxStep);
            if (!_opening)
            {
                _closeTime += step;
                return;
            }
            if (_settledFrames < SettledFrames && _settleWaited < MaxSettleSeconds)
            {
                _settleWaited += delta;
                _settledFrames = delta < SettledFrameSeconds ? _settledFrames + 1 : 0;
                return;
            }
            if (_openTime <= 0f)
            {
                UiSounds.Find().Play(SoundId.UiGateOpen);
            }
            _openTime += step;
        }

        private void Animate()
        {
            if (_opening)
            {
                _bars.Set(_closeTime, _openTime);
                SetLabel(_bars.Plate);
                if (_openTime >= OpenSeconds)
                {
                    _opening = false;
                    Closed = false;
                    _bars.Hide();
                    _root.SetActive(false);
                    ReleaseNavigation();
                }
                return;
            }
            _bars.Set(_closeTime, -1f);
            // 日本語の名前は、英字の後から。
            SetLabel(UiEase.Clamp01((_closeTime - GateAct.Lock + 0.02f) / 0.1f));
        }

        // 札の文字（札と一緒に濃さを変え、少し横から入る）。
        private void SetLabel(float alpha)
        {
            foreach (Text text in new[] { _label, _sub })
            {
                if (text == null)
                {
                    continue;
                }
                text.rectTransform.anchoredPosition = new Vector2(-46f * (1f - UiEase.OutCubic(alpha)), text.rectTransform.anchoredPosition.y);
                Color c = text.color;
                c.a = alpha;
                text.color = c;
            }
        }

        private void HoldNavigation()
        {
            NavigationGate gate = NavigationGate.Current;
            if (gate != null && !_navHeld)
            {
                gate.Hold(this);
                _navHeld = true;
            }
        }

        private void ReleaseNavigation()
        {
            if (!_navHeld)
            {
                return;
            }
            _navHeld = false;
            NavigationGate gate = NavigationGate.Current;
            if (gate != null)
            {
                gate.Release(this);
            }
        }
    }
}
