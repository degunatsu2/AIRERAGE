using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// ランキングの表の 1 行（RankingScreen。docs/23 6.25）: 順位の札（1〜3 位は金・銀・銅）・絵（キャラクターのロゴか段位の紋章）・名前・小さな行・
    /// 値・右端の小さな値。出すときは右から順に滑り込む。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class RankingRowView : MonoBehaviour
    {
        /// <summary>1 行が滑り込む長さと、次の行までの間（秒）。</summary>
        public const float SlideSeconds = 0.24f;
        public const float StaggerSeconds = 0.035f;

        [SerializeField] private SlantedPlate _back;
        [SerializeField] private SlantedPlate _tile;
        [SerializeField] private Text _rank;
        [SerializeField] private RawImage _icon;
        [SerializeField] private Text _name;
        [SerializeField] private Text _detail;
        [SerializeField] private Text _value;
        [SerializeField] private Text _side;

        // 順位の札と小さな文字の色。
        private static readonly Color TileIdle = new Color(0.2f, 0.235f, 0.34f, 1f);
        private static readonly Color Soft = new Color(0.78f, 0.83f, 0.92f);

        private CanvasGroup _group;
        private Vector2 _home;
        private bool _hasHome;
        private float _startAt = -10f;

        public string RankText => _rank.text;
        public string NameText => _name.text;
        public string ValueText => _value.text;
        public string SideText => _side.text;

        /// <summary>自分の行として強調しているか（テスト用）。</summary>
        public bool Highlighted { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(SlantedPlate back, SlantedPlate tile, Text rank, RawImage icon, Text title, Text detail, Text value, Text side)
        {
            _back = back;
            _tile = tile;
            _rank = rank;
            _icon = icon;
            _name = title;
            _detail = detail;
            _value = value;
            _side = side;
        }

        /// <summary>中身を入れて出す。order は上から何番目か（滑り込む順）、accent は強調の色。</summary>
        public void Show(string rank, Color rankColor, Texture icon, Color iconColor, string title, string detail, string value, string side, bool highlight,
            Color accent, int order, bool animate)
        {
            Prepare();
            gameObject.SetActive(true);
            Highlighted = highlight;
            _rank.text = rank;
            _tile.gameObject.SetActive(rank.Length > 0);
            // 1〜3 位は金・銀・銅、自分の行は墨、ほかは台より明るい墨。
            bool metal = rankColor != Color.white;
            Color face = metal ? rankColor : highlight ? Skin.Ink : TileIdle;
            _tile.color = face;
            _rank.color = metal ? Skin.On(face) : Color.white;
            _icon.enabled = icon != null;
            _icon.texture = icon;
            _icon.color = iconColor;
            _name.text = title;
            // 自分の行は画面の色の札に、明るさに合った文字。
            Color ink = highlight ? Skin.On(accent) : Color.white;
            _name.color = ink;
            _value.color = ink;
            Color soft = highlight ? ink : Soft;
            _detail.color = soft;
            _side.color = soft;
            _detail.text = detail;
            // 小さな行がなければ、名前を行の真ん中に。
            Vector2 at = _name.rectTransform.anchoredPosition;
            _name.rectTransform.anchoredPosition = new Vector2(at.x, detail.Length > 0 ? 8f : 0f);
            _value.text = value;
            _side.text = side;
            _back.color = highlight ? new Color(accent.r, accent.g, accent.b, 1f) : Skin.InkLift;
            _startAt = animate ? Time.unscaledTime + order * StaggerSeconds : -10f;
            Pose();
        }

        /// <summary>行の位置を変える（自分の行を離して置くとき）。</summary>
        public void Place(float y)
        {
            Prepare();
            _home = new Vector2(_home.x, y);
            Pose();
        }

        public void Hide()
        {
            Highlighted = false;
            gameObject.SetActive(false);
        }

        /// <summary>滑り込みを終わらせる（画像の確認・テスト用）。</summary>
        public void Settle()
        {
            _startAt = -10f;
            if (_hasHome)
            {
                Pose();
            }
        }

        private void Prepare()
        {
            if (_group == null)
            {
                _group = GetComponent<CanvasGroup>();
            }
            if (!_hasHome)
            {
                _home = ((RectTransform)transform).anchoredPosition;
                _hasHome = true;
            }
        }

        private void Update()
        {
            Pose();
        }

        private void Pose()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - _startAt) / SlideSeconds);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            ((RectTransform)transform).anchoredPosition = _home + new Vector2((1f - ease) * 90f, 0f);
            _group.alpha = t;
        }
    }
}
