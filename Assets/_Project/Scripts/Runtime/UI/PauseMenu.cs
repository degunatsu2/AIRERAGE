using System.Collections.Generic;
using System.Reflection;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 一時停止のメニュー（docs/15 T6-1。オフラインの試合: トレーニング、検証用のシーン、ローカル対戦）。Esc かゲームパッドの Start
    /// （入力の Pause。ローカル対戦ではだれの機器でも）で開き、シミュレーションを止める（IPauseTarget）。項目: RESUME（続ける）、
    /// RESET POSITION（出現位置に戻す。Backspace と同じ。対戦では出さない）、BACK TO MENU（App のシーンから始めたときだけ）。もう一度 Pause か、戻る操作で閉じる（RESUME と同じ）。Esc は Pause でも UI の戻る操作でもあるので、
    /// 1 回の押下で開け閉めは 1 回だけにする（戻る操作で閉じた同じフレームに、Pause で開き直さない。ユーザーの指摘、2026-10-17）。
    /// 検証用のシーンを直接再生したときは EventSystem がないので、開くときに作る。
    /// 開いている間は、OnGUI で描く試合の表示（右上の札・円形ゲージの名前・技の札・トレーニングの表示など）を止める。IMGUI は uGUI の
    /// メニューより手前に描かれるので、メニューの上に重なっていた（ユーザーの指摘、2026-11-08。メニューはすべてより手前に出す）。閉じたら戻す。
    /// 開くと、一時停止の印の 2 本の棒が真ん中でぴたりと止まり、左右へ開いて項目の面になる（PauseAct。docs/15 6.80）。試合は押した瞬間に止まり、項目は
    /// 次のフレームから選べる。閉じると試合はすぐ続き、棒だけが 0.15 秒で消える。
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        /// <summary>操作の説明（キーの札。HintBar）の名前。</summary>
        public const string HintName = "Hints";

        [Tooltip("止める実行（SimulationRunner か LocalMatchRunner。IPauseTarget）")]
        [SerializeField] private MonoBehaviour _runner;
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private GameObject _panel;
        [SerializeField] private MenuOption _resume;
        [SerializeField] private MenuOption _reset;
        [SerializeField] private MenuOption _menu;

        private InputAction _pause;
        private InputActionMap _camera;
        private bool _cameraWasEnabled;
        private IPauseTarget _target;
        private GameFlow _flow;
        private float _speedBefore = 1f;
        private int _selectAtFrame = -1;
        private int _toggledAtFrame = -1;
        private readonly List<Behaviour> _hiddenHuds = new List<Behaviour>();
        private readonly PauseAct _act = new PauseAct();
        private ShapeCanvas _back;
        private Graphic _dim;
        private CanvasGroup _hint;
        private float _openedAt = -10f;
        private float _closedAt = -10f;

        // 開いている間に止める表示の名前空間（OnGUI で描く試合の表示と、トレーニングの表示）。
        private static readonly string[] HudNamespaces =
        {
            "Airerage.Runtime.Presentation", "Airerage.Runtime.DebugTools", "Airerage.Runtime.Tutorial",
        };

        /// <summary>開いている間に止めている表示の数（テスト用）。</summary>
        public int HiddenHudCount => _hiddenHuds.Count;

        /// <summary>開いているか。</summary>
        public bool IsOpen => _panel != null && _panel.activeSelf;

        public MenuOption Resume => _resume;
        public MenuOption ResetPosition => _reset;
        public MenuOption BackToMenu => _menu;

        private void Awake()
        {
            _target = _runner as IPauseTarget;
            if (_target == null || _inputActions == null || _panel == null || _resume == null || _reset == null || _menu == null)
            {
                Debug.LogError($"{name}: 実行（IPauseTarget）・入力・画面・項目のどれかが設定されていません", this);
                enabled = false;
                return;
            }
            _pause = _inputActions.FindAction("Player/Pause", throwIfNotFound: true);
            _camera = _inputActions.FindActionMap("Camera", throwIfNotFound: true);
            _resume.Clicked.AddListener(Close);
            _reset.Clicked.AddListener(() =>
            {
                _target.ResetPlayer();
                Close();
            });
            _menu.Clicked.AddListener(() =>
            {
                if (_flow != null && !_flow.IsLoading)
                {
                    Close();
                    _flow.ShowMenu();
                }
            });
            foreach (MenuOption item in new[] { _resume, _reset, _menu })
            {
                item.Cancelled += Close;
            }
            _panel.SetActive(false);
            // 後ろの絵（閉じた後の動きも出すので、項目の入れ物の外に置く）。題と暗い面は、この絵に合わせて出す。
            _back = ShapeCanvas.Create(_panel.transform.parent, "PauseAct", PaintBack);
            _back.transform.SetSiblingIndex(_panel.transform.GetSiblingIndex());
            _back.enabled = false;
            Transform title = _panel.transform.Find("Title");
            if (title != null)
            {
                title.gameObject.SetActive(false);
            }
            // 暗い面は、後ろの絵（棒・帯・題）の下に敷く。上に重なると、白い題が灰色に沈む。
            Transform dim = _panel.transform.Find("Dim");
            if (dim != null)
            {
                _dim = dim.GetComponent<Graphic>();
                dim.SetParent(_panel.transform.parent, false);
                dim.SetSiblingIndex(_back.transform.GetSiblingIndex());
                dim.gameObject.SetActive(false);
            }
            Transform hint = _panel.transform.Find(HintName);
            _hint = hint != null ? hint.GetComponent<CanvasGroup>() : null;
        }

        private void PaintBack(ShapeBrush brush, float width)
        {
            float now = Time.unscaledTime;
            _act.Paint(brush, width, now - _openedAt, IsOpen ? -1f : now - _closedAt, MenuUiAccent);
        }

        // 棒と線の色（メニューの水色）。
        private static readonly Color MenuUiAccent = new Color(0.35f, 0.85f, 1f);

        private void AnimateBack()
        {
            bool show = IsOpen || Time.unscaledTime - _closedAt < PauseAct.ExitSeconds;
            if (_back.enabled != show)
            {
                _back.enabled = show;
                if (_dim != null)
                {
                    _dim.gameObject.SetActive(show);
                }
            }
            if (!show)
            {
                return;
            }
            _back.Repaint();
            float since = Time.unscaledTime - _openedAt;
            if (_dim != null)
            {
                _dim.canvasRenderer.SetAlpha(IsOpen ? PauseAct.Dim(since) : 1f - UiEase.Clamp01((Time.unscaledTime - _closedAt) / 0.1f));
            }
            if (!IsOpen)
            {
                return;
            }
            if (_hint != null)
            {
                // 操作の案内は、面が開ききってから。
                _hint.alpha = UiEase.Clamp01((since - PauseAct.Settled) / 0.12f);
            }
        }

        private void Start()
        {
            _flow = FindFirstObjectByType<GameFlow>();
            _menu.gameObject.SetActive(_flow != null);
            _reset.gameObject.SetActive(_target.CanResetPosition);
            if (_runner is ITimeAttackFeed timeAttack && timeAttack.TimeAttack != null)
            {
                // タイムアタック（docs/23 T10-8）: 出現位置に戻すのではなく、やり直す（Backspace と同じ）。
                _reset.SetLabel("RETRY");
            }
            if (_runner is IReplayFeed)
            {
                // リプレイ（docs/23 T10-10）は、リプレイの一覧へ戻る（GameFlow.ShowMenu が一覧から始める）。
                _menu.SetLabel("REPLAYS");
            }
        }

        private void OnEnable()
        {
            _pause?.Enable();
        }

        private void OnDisable()
        {
            _pause?.Disable();
            ShowHuds();
        }

        private void Update()
        {
            AnimateBack();
            if (_selectAtFrame >= 0 && Time.frameCount >= _selectAtFrame && IsOpen)
            {
                _selectAtFrame = -1;
                _resume.SelectQuietly();
            }
            if (_pause.WasPressedThisFrame() && _toggledAtFrame != Time.frameCount)
            {
                if (IsOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }
        }

        /// <summary>開いて、シミュレーションを止める。</summary>
        public void Open()
        {
            if (IsOpen)
            {
                return;
            }
            EnsureEventSystem();
            _toggledAtFrame = Time.frameCount;
            _speedBefore = _target.SpeedScale;
            _target.SpeedScale = 0f;
            // 開いている間は、ゲームの入力（キャラクターの操作、位置のリセット、カメラのズーム）を受け付けない（十字キーで項目を
            // 選ぶとカメラが寄り引きしていた。ユーザーの指摘、2026-10-19）。
            _target.InputBlocked = true;
            _cameraWasEnabled = _camera.enabled;
            _camera.Disable();
            UiSounds.Find().Play(SoundId.UiPause);
            HideHuds();
            _panel.SetActive(true);
            _openedAt = Time.unscaledTime;
            int shown = 0;
            foreach (MenuOption item in new[] { _resume, _reset, _menu })
            {
                if (item.gameObject.activeSelf)
                {
                    item.Enter(PauseAct.Spread + 0.03f + 0.04f * shown++, new Vector2(-150f, 0f));
                }
            }
            AnimateBack();
            // 開いたボタン（Esc は戻る操作でもある）で、そのまま閉じないよう、項目を選ぶのは次のフレーム。
            EventSystem.current.SetSelectedGameObject(null);
            _selectAtFrame = Time.frameCount + 1;
        }

        /// <summary>閉じて、シミュレーションを続ける。</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            _panel.SetActive(false);
            _closedAt = Time.unscaledTime;
            AnimateBack();
            ShowHuds();
            _selectAtFrame = -1;
            _toggledAtFrame = Time.frameCount;
            _target.SpeedScale = _speedBefore > 0f ? _speedBefore : 1f;
            _target.InputBlocked = false;
            if (_cameraWasEnabled)
            {
                _camera.Enable();
            }
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        // OnGUI で描く表示を止める（動いているものだけ。閉じたら、止めたものだけを戻す）。
        private void HideHuds()
        {
            _hiddenHuds.Clear();
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour.enabled && DrawsHud(behaviour.GetType()))
                {
                    behaviour.enabled = false;
                    _hiddenHuds.Add(behaviour);
                }
            }
        }

        private void ShowHuds()
        {
            foreach (Behaviour hud in _hiddenHuds)
            {
                if (hud != null)
                {
                    hud.enabled = true;
                }
            }
            _hiddenHuds.Clear();
        }

        private static bool DrawsHud(System.Type type)
        {
            if (System.Array.IndexOf(HudNamespaces, type.Namespace) < 0)
            {
                return false;
            }
            return type.GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null;
        }

        /// <summary>EventSystem がなければ作る（検証用のシーン・試合のシーンを直接再生したとき。App のシーンにはある）。</summary>
        internal static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
