using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メインメニューの背景の連動（D-88 の B7。ユーザーの選択、2026-11-07）: 右側に、選んでいる項目の名前の見出しの札（HeadingPlate）を出し、
    /// その下に説明（日本語 ／ 英語は言語の設定に従う）。項目を変えると、前の札は左へ抜けて消え、新しい札が右から入る。
    /// 見出しの札は白地に黒の文字で、縁と裏の札は項目の色（MenuOption.Accent。札の縁・裏の札・縁を回る光・左の絵と同じ色。2026-11-08 の
    /// ユーザーの要望。それまでは項目の色の縁取りの大きな文字）。
    /// 2026-12-26 からは、見出しの札の代わりに、右いっぱいの大きな名前と、項目ごとに姿を変えるキャラクター（MenuHero。docs/15 6.84）を出す。
    /// 左の白い背景（MainMenuPanel。D-91）の斜めの帯も、選んでいる項目の色にする。説明は白地に黒の文字の説明の札（DescriptionPlate。縁と
    /// 裏の札は項目の色。ステージ選択と同じ。2026-11-08）。項目を変えると、説明の札も見出しの札と同じように右の端へ畳まれ、新しい文で
    /// 伸びて出る（2026-12-25）。
    /// </summary>
    public sealed class MainMenuBackdrop : MonoBehaviour
    {
        [SerializeField] private MenuOption[] _items = new MenuOption[0];
        [SerializeField] private string[] _english = new string[0];
        [SerializeField] private string[] _japanese = new string[0];
        [Tooltip("主役（大きな名前とキャラクター）と、項目ごとの姿")]
        [SerializeField] private MenuHero _hero;
        [SerializeField] private MenuPose[] _poses = new MenuPose[0];
        [Tooltip("名前の見出しの札（主役を出す画面では使わない）")]
        [SerializeField] private HeadingPlate _heading;
        [SerializeField] private DescriptionPlate _description;
        [Tooltip("左の背景（項目の色の帯。D-91）")]
        [SerializeField] private MainMenuPanel _panel;
        [Tooltip("左上の見出しの面（後ろの面の色を選んだ項目の色に移す）")]
        [SerializeField] private HeadingSlab _logo;
        [Tooltip("下の操作の説明の帯（上の線を選んだ項目の色に）")]
        [SerializeField] private HintBar _hint;

        // 説明の札が右の端へ畳まれる秒と、右の端から伸びて出る秒（見出しの札 HeadingPlate と同じ動きで、少し後）。
        private const float FoldSeconds = 0.08f;
        private const float UnfoldAt = 0.1f;
        private const float UnfoldSeconds = 0.3f;

        private float _changedAt = -10f;
        private int _shown = -1;
        private string _text = string.Empty;
        private Color _accent;
        // 畳み終わったら入れ替える文があるか。
        private bool _textPending;
        // 項目の説明の代わりに出す知らせ（空ならなし）と、その色。
        private string _notice = string.Empty;
        private Color _noticeAccent;

        /// <summary>項目（上から順。テストと撮影用）。</summary>
        public MenuOption[] Items => _items;

        /// <summary>今出している項目（テスト用。まだなければ -1）。</summary>
        public int Shown => _shown;

        /// <summary>今出している名前（テスト用）。</summary>
        public string Word => _hero != null ? _hero.Word : _heading != null ? _heading.Word : string.Empty;

        /// <summary>主役（なければ null。テスト用）。</summary>
        public MenuHero Hero => _hero;

        /// <summary>選んでいる項目の色（まだなければ最初の項目の色）。</summary>
        public Color Accent => _items.Length == 0 || _items[Mathf.Max(0, _shown)] == null ? MenuAccents.Default : _items[Mathf.Max(0, _shown)].Accent;

        /// <summary>名前の見出しの札（テスト用）。</summary>
        public HeadingPlate Heading => _heading;

        /// <summary>左の背景（テスト用）。</summary>
        public MainMenuPanel Panel => _panel;

        /// <summary>左上の見出しの面（テスト用）。</summary>
        public HeadingSlab Logo => _logo;

        /// <summary>今出している説明（畳んでいる間は、次に出す説明。テスト用）。</summary>
        public string Description => _textPending ? _text : _description != null ? _description.Value : string.Empty;

        /// <summary>説明の札（テスト用）。</summary>
        public DescriptionPlate DescriptionPlate => _description;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(MenuOption[] items, string[] english, string[] japanese, HeadingPlate heading, DescriptionPlate description, MainMenuPanel panel,
            HeadingSlab logo = null, HintBar hint = null, MenuHero hero = null, MenuPose[] poses = null)
        {
            _hint = hint;
            _hero = hero;
            _poses = poses ?? new MenuPose[0];
            _panel = panel;
            _logo = logo;
            _items = items;
            _english = english;
            _japanese = japanese;
            _heading = heading;
            _description = description;
        }

        private void Awake()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                int index = i;
                if (_items[i] != null)
                {
                    _items[i].Selected += () => Show(index);
                }
            }
        }

        private void OnEnable()
        {
            // 画面を出し直したときは、前の名前の動きを残さない（見出しの札も自分で消す）。
            _shown = -1;
            _textPending = false;
            if (_description != null)
            {
                // 項目を選ぶまで説明の札は見せない。
                Unfold(0f);
            }
        }

        /// <summary>index の項目の名前と説明を出す。</summary>
        public void Show(int index)
        {
            if (index < 0 || index >= _items.Length || index == _shown)
            {
                return;
            }
            bool first = _shown < 0;
            _shown = index;
            if (_heading != null && _items[index] != null)
            {
                _heading.Show(_items[index].Label, _items[index].Accent);
            }
            if (_hero != null && _items[index] != null)
            {
                float side = _panel != null ? _panel.rectTransform.anchorMax.x : 0.42f;
                _hero.Show(_items[index].Label, _items[index].Accent, index < _poses.Length ? _poses[index] : new MenuPose(string.Empty, 60f, 1.7f, -0.05f), side);
            }
            if (_panel != null && _items[index] != null)
            {
                _panel.Select(index, _items[index].Accent);
                _panel.SetWord(_items[index].Label);
            }
            if (_logo != null && _items[index] != null)
            {
                _logo.SetAccent(_items[index].Accent);
            }
            if (_hint != null && _items[index] != null)
            {
                _hint.SetAccent(_items[index].Accent);
            }
            Describe(first);
        }

        /// <summary>
        /// 説明の札に、項目の説明の代わりに出す知らせ（ネットワーク対戦の接続の様子など）。空にすると、選んでいる項目の説明に戻る。
        /// accent は札の後ろの面の色。
        /// </summary>
        public void SetNotice(string text, Color accent)
        {
            text ??= string.Empty;
            if (text == _notice)
            {
                return;
            }
            _notice = text;
            _noticeAccent = accent;
            if (_shown >= 0)
            {
                Describe(false);
            }
        }

        /// <summary>今出している知らせ（なければ空。テスト用）。</summary>
        public string Notice => _notice;

        // 今の項目の説明か、知らせを、説明の札に出す。
        private void Describe(bool first)
        {
            if (_description != null && _items[_shown] != null)
            {
                bool notice = _notice.Length > 0;
                string text = notice ? _notice : Loc.T(At(_english, _shown), At(_japanese, _shown));
                _accent = notice ? _noticeAccent : _items[_shown].Accent;
                if (!first && text == Description)
                {
                    // 同じ説明（CPU の強さの画面）は、畳まずにそのまま。
                    return;
                }
                _text = text;
                _textPending = true;
            }
            _changedAt = Time.unscaledTime - (first ? FoldSeconds : 0f);
            if (!Application.isPlaying)
            {
                // 再生していないとき（画面を撮る道具）は、出しきった形で見せる。
                _changedAt = -10f;
            }
            Animate();
        }

        private static string At(string[] texts, int index) => texts != null && index < texts.Length ? texts[index] : string.Empty;

        private void Update()
        {
            Animate();
        }

        private void Animate()
        {
            if (_description == null || _shown < 0)
            {
                return;
            }
            float t = Time.unscaledTime - _changedAt;
            if (t < FoldSeconds)
            {
                Unfold(1f - UiEase.InCubic(t / FoldSeconds));
                return;
            }
            if (_textPending)
            {
                _textPending = false;
                _description.Show(_text, _accent);
            }
            Unfold(UiEase.Glide(UiEase.Span(t, UnfoldAt, UnfoldSeconds)));
        }

        // 説明の札を、右の端を基準に width（0〜1）の幅にする（0 なら見せない）。
        private void Unfold(float width)
        {
            _description.transform.localScale = new Vector3(Mathf.Max(0.001f, width), 1f, 1f);
            DescriptionGroup().alpha = width > 0f ? 1f : 0f;
        }

        private CanvasGroup DescriptionGroup()
        {
            CanvasGroup group = _description.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = _description.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;
            }
            return group;
        }
    }
}
