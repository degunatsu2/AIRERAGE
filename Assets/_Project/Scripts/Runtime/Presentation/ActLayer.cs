using System;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 画面いっぱいの演出の、重なりの順（後の物ほど手前）。同じ順の層どうしは、どちらが手前か決まらないので、1 つの演出に 1 つの順を割り当てる。
    /// </summary>
    public enum ActOrder
    {
        /// <summary>物が現れる 3 秒前からの枠。</summary>
        Appearing,

        /// <summary>必殺技の暗転・窓・名前の帯。</summary>
        Super,

        /// <summary>命中・撃破・復帰・コインの獲得。</summary>
        Battle,

        /// <summary>拠点での確定。</summary>
        Banking,

        /// <summary>お知らせの帯（100 枚のコインの予告など）。</summary>
        NoticeBand,

        /// <summary>コンボの表示（帯の下に数字が隠れないように、帯より手前）。</summary>
        Combo,

        /// <summary>タイムアタックの結果。</summary>
        TimeResult,

        /// <summary>始まりの合図・決着の札・結果。</summary>
        Match,

        /// <summary>ミッションの結果。</summary>
        Verdict,

        /// <summary>チュートリアルの COMPLETE!。</summary>
        Tutorial,

        /// <summary>試合の後のリプレイの黒い帯と題。</summary>
        Replay,
    }

    /// <summary>
    /// 試合の画面いっぱいに、図形の演出（UI/Shapes の Act。始まりの合図・決着・撃破など）を描く層（docs/15 6.80）。
    /// 持ち主が Update で毎フレーム <see cref="Draw"/> を呼ぶと、そのフレームだけ描く（呼ばないフレームは消えて、何も計算しない）。
    /// 試合の表示（OnGUI）より奥、試合の画面より手前。メニュー（一時停止・結果）の Canvas より奥。
    /// 座標は、画面の真ん中が原点、高さが 1080（上が正）。
    /// </summary>
    public sealed class ActLayer : ShapeGraphic
    {
        /// <summary>重なりの順の基準（メニューの Canvas は 0 以上なので、ActOrder を足しても 0 より小さい値にする）。</summary>
        public const int Order = -20;

        private Canvas _canvas;
        private Action<ShapeBrush, float> _painter;
        private int _drawn = -1;

        /// <summary>今、何か描いているか（テスト用）。</summary>
        public bool Showing => _canvas != null && _canvas.enabled;

        /// <summary>owner の下に層を作る。</summary>
        public static ActLayer Create(Component owner, string name, ActOrder order)
        {
            var host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(owner.transform, false);
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Order + (int)order;
            var go = new GameObject("Shapes", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(host.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var layer = go.AddComponent<ActLayer>();
            layer.raycastTarget = false;
            layer._canvas = canvas;
            canvas.enabled = false;
            return layer;
        }

        /// <summary>このフレームに painter で描く。</summary>
        public void Draw(Action<ShapeBrush, float> painter)
        {
            _painter = painter;
            _drawn = Time.frameCount;
            if (!_canvas.enabled)
            {
                _canvas.enabled = true;
            }
            SetVerticesDirty();
        }

        /// <summary>画面の位置（ピクセル。左下が原点）を、描く座標にする。</summary>
        public static Vector2 FromScreen(Vector2 screen)
        {
            float unit = Mathf.Max(1f, Screen.height) / Height;
            return new Vector2((screen.x - Screen.width * 0.5f) / unit, (screen.y - Screen.height * 0.5f) / unit);
        }

        /// <summary>描く座標での、画面の幅。</summary>
        public static float ScreenWidth => Screen.width * Height / Mathf.Max(1f, Screen.height);

        private void LateUpdate()
        {
            if (_canvas != null && _canvas.enabled && _drawn != Time.frameCount)
            {
                _canvas.enabled = false;
                _painter = null;
            }
        }

        protected override void Paint(ShapeBrush brush, float width)
        {
            _painter?.Invoke(brush, width);
        }
    }
}
