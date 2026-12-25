using System;
using UnityEngine;
using UnityEngine.UI;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 「はい」「いいえ」の確認。ゲームを終了する前（ユーザーの要望、2026-10-20）と、ショップで購入する前（2026-12-25）に出す。
    /// 最初は「いいえ」を選ぶ。はいで Show に渡した onYes、いいえか戻る操作（Esc・B）で閉じて onCancel へ。後ろは暗くし、クリックを通さない。開いた直後の少しの間は決定と戻るを受け付けない（開いたキーで閉じないように）。
    /// 日本語は日本語の字体で書く（GameFonts.Japanese）。
    /// 出るときは、左右から走った線が上下へ開いて帯になり、その上で窓が開く（DialogAct。docs/15 6.80）。決定を受け付け始める 0.2 秒までに終わる。
    /// </summary>
    public sealed class ConfirmDialog : MonoBehaviour
    {
        private const float InputGuardSeconds = 0.2f;

        [SerializeField] private Text _message;
        [SerializeField] private MenuOption _yes;
        [SerializeField] private MenuOption _no;

        private Action _onYes;
        private Action _onCancel;
        private float _shownAt;
        private ShapeCanvas _band;
        private Graphic _dim;
        private RectTransform _plate;
        private Color _accent;

        public bool IsShowing => gameObject.activeSelf;
        public MenuOption Yes => _yes;
        public MenuOption No => _no;
        public string Message => _message != null ? _message.text : string.Empty;

        /// <summary>ゲームを終了する前の文（英語と日本語）。</summary>
        public const string QuitEnglish = "QUIT THE GAME?";
        public const string QuitJapanese = "ゲームを終了しますか？";

        private void Awake()
        {
            if (_message == null || _yes == null || _no == null)
            {
                Debug.LogError($"{name}: 確認の項目が設定されていません", this);
                enabled = false;
                return;
            }
            _yes.Clicked.AddListener(() =>
            {
                if (Guarded())
                {
                    return;
                }
                Hide();
                Action onYes = _onYes;
                _onYes = null;
                _onCancel = null;
                onYes?.Invoke();
            });
            _no.Clicked.AddListener(Cancel);
            _yes.Cancelled += Cancel;
            _no.Cancelled += Cancel;
            Link(_yes.Button, _no.Button);
            Link(_no.Button, _yes.Button);
            _plate = (RectTransform)_message.transform.parent;
            _accent = _no.Accent;
            _band = ShapeCanvas.Create(transform, "Band", (brush, width) => DialogAct.Paint(brush, width, Time.unscaledTime - _shownAt, _accent));
            _band.transform.SetSiblingIndex(_plate.GetSiblingIndex());
            Transform dim = transform.Find("Dim");
            _dim = dim != null ? dim.GetComponent<Graphic>() : null;
        }

        private void Update()
        {
            Animate();
        }

        // 帯と窓の開き方。
        private void Animate()
        {
            if (_band == null)
            {
                return;
            }
            float t = Time.unscaledTime - _shownAt;
            _band.Repaint();
            Vector2 open = DialogAct.Plate(t);
            _plate.localScale = new Vector3(open.x, open.y, 1f);
            if (_dim != null)
            {
                _dim.canvasRenderer.SetAlpha(DialogAct.Dim(t));
            }
        }

        // 左右で「はい」と「いいえ」を行き来する。
        private static void Link(Selectable item, Selectable other)
        {
            item.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = other,
                selectOnRight = other,
            };
        }

        /// <summary>
        /// 出す（「いいえ」を選ぶ）。文は英語と日本語で渡す。onYes は「はい」で閉じた後に、onCancel は「いいえ」と戻るで閉じた後に呼ぶ。
        /// </summary>
        public void Show(string english, string japanese, Action onYes, Action onCancel)
        {
            _onYes = onYes;
            _onCancel = onCancel;
            _shownAt = Time.unscaledTime;
            // 言語の設定に合わせる（日本語なら日本語の字体）。
            LocalizedText.Show(_message, english, japanese);
            foreach (Text text in new[] { _yes.LabelText, _no.LabelText })
            {
                text.font = GameFonts.Switch(text.font, Loc.Japanese);
            }
            _yes.SetLabel(Loc.T("YES", "はい"));
            _no.SetLabel(Loc.T("NO", "いいえ"));
            gameObject.SetActive(true);
            _yes.Enter(DialogAct.Cross + 0.03f, new Vector2(-60f, 0f));
            _no.Enter(DialogAct.Cross + 0.06f, new Vector2(60f, 0f));
            Animate();
            _no.SelectQuietly();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Cancel()
        {
            if (Guarded())
            {
                return;
            }
            Hide();
            Action onCancel = _onCancel;
            _onYes = null;
            _onCancel = null;
            onCancel?.Invoke();
        }

        // 開いた直後か（開いたキーの決定・戻るを受け付けない）。
        private bool Guarded()
        {
            return !gameObject.activeSelf || Time.unscaledTime - _shownAt < InputGuardSeconds;
        }
    }
}
