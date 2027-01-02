using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// サウンドテスト（L-5。docs/23 6.29）の曲の進み具合の帯。斜めの細い帯の上に、前奏（灰色）とループ（イメージカラー）の区間、
    /// 聞いた所までの明るい塗り、今の位置の白い縦の線を描く（音楽プレイヤーのシークバーと同じ見方。ループの区間が見えるのは
    /// ゲームの曲の決まりの「前奏 1 回 → ループ」を見せるため）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TrackTimeline : MaskableGraphic
    {
        [SerializeField] private float _slant = 0.6f;
        [SerializeField] private Color _back = new Color(1f, 1f, 1f, 0.12f);
        [SerializeField] private Color _intro = new Color(0.62f, 0.64f, 0.7f, 0.55f);
        [SerializeField] private Color _loop = new Color(0.68f, 0.56f, 1f, 0.55f);
        [SerializeField] private Color _played = new Color(1f, 1f, 1f, 0.9f);

        private float _introEnd = -1f;
        private float _position = -1f;

        /// <summary>前奏の終わり（曲の長さの割合。負なら曲を出していない）。</summary>
        public float IntroEnd => _introEnd;

        /// <summary>今の位置（曲の長さの割合。負なら止めている）。</summary>
        public float Position => _position;

        /// <summary>色を決める（ループの区間の色はイメージカラー）。</summary>
        public void Configure(float slant, Color loop)
        {
            _slant = slant;
            _loop = new Color(loop.r, loop.g, loop.b, 0.6f);
            raycastTarget = false;
            SetVerticesDirty();
        }

        /// <summary>
        /// 前奏の終わり introEnd と今の位置 position（どちらも曲の長さ〈ループの終わりまで〉の割合。負なら出さない）を変える。
        /// 変わったときだけ描き直す（画面の 1/2000 より小さい動きは描き直さない）。
        /// </summary>
        public void Set(float introEnd, float position)
        {
            if (Mathf.Abs(introEnd - _introEnd) < 0.0005f && Mathf.Abs(position - _position) < 0.0005f)
            {
                return;
            }
            _introEnd = introEnd;
            _position = position;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float shift = r.height * _slant;
            float width = r.width - shift;
            Band(vh, r, shift, width, 0f, 1f, _back);
            if (_introEnd >= 0f)
            {
                float intro = Mathf.Clamp01(_introEnd);
                if (intro > 0f)
                {
                    Band(vh, r, shift, width, 0f, intro, _intro);
                }
                Band(vh, r, shift, width, intro, 1f, _loop);
            }
            if (_position >= 0f)
            {
                float at = Mathf.Clamp01(_position);
                // 聞いた所まで（下半分だけ明るく塗り、区間の色も見えるように）。
                Band(vh, new Rect(r.x, r.y, r.width, r.height * 0.45f), shift * 0.45f, width, 0f, at, _played);
                // 今の位置の縦の線（帯より少し高い）。
                float x = r.xMin + width * at;
                float half = Mathf.Max(1.5f, r.height * 0.08f);
                var bl = new Vector2(x - half, r.yMin - r.height * 0.35f);
                var br = new Vector2(x + half, r.yMin - r.height * 0.35f);
                var tr = new Vector2(x + half + shift * 1.7f, r.yMax + r.height * 0.35f);
                var tl = new Vector2(x - half + shift * 1.7f, r.yMax + r.height * 0.35f);
                Quad(vh, bl, br, tr, tl, Color.white);
            }
            UiEdgeSmoothing.Apply(vh, this);
        }

        // 帯の u0〜u1 の区間（左の辺に平行な 2 本の線の間）を塗る。
        private static void Band(VertexHelper vh, Rect r, float shift, float width, float u0, float u1, Color color)
        {
            if (u1 <= u0 || color.a <= 0f)
            {
                return;
            }
            var bl = new Vector2(r.xMin + width * u0, r.yMin);
            var br = new Vector2(r.xMin + width * u1, r.yMin);
            var tr = new Vector2(r.xMin + shift + width * u1, r.yMax);
            var tl = new Vector2(r.xMin + shift + width * u0, r.yMax);
            Quad(vh, bl, br, tr, tl, color);
        }

        private static void Quad(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color color)
        {
            int start = vh.currentVertCount;
            vh.AddVert(bl, color, Vector2.zero);
            vh.AddVert(br, color, Vector2.zero);
            vh.AddVert(tr, color, Vector2.zero);
            vh.AddVert(tl, color, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
