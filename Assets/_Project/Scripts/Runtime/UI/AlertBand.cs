using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 画面を横切る知らせの帯（試合の途中の知らせと同じ絵 <see cref="AlertAct"/>。docs/15 6.84）を、メニューの画面で出す部品。キャラクター選択で全員がそろったときの
    /// 「ALL READY」に使う。
    /// </summary>
    public sealed class AlertBand : ShapeGraphic
    {
        private readonly AlertAct _act = new AlertAct();
        private string _title = string.Empty;
        private Color _accent = Color.white;
        private float _y;
        private float _seconds;
        private float _at = -100f;
        private bool _drawn;

        /// <summary>出しているか。</summary>
        public bool Showing => Time.unscaledTime - _at < _seconds;

        /// <summary>parent の最後の子として、画面いっぱいに作る。</summary>
        public static AlertBand Create(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var band = go.AddComponent<AlertBand>();
            band.raycastTarget = false;
            return band;
        }

        /// <summary>題 title の帯を、画面の真ん中から y だけ上（1080 の画面で数える）に、seconds 秒出す。</summary>
        public void Play(string title, Color accent, float y, float seconds)
        {
            _title = title;
            accent.a = 1f;
            _accent = accent;
            _y = y;
            _seconds = seconds;
            _at = Time.unscaledTime;
            SetVerticesDirty();
        }

        /// <summary>すぐに消す。</summary>
        public void Stop()
        {
            _at = -100f;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (Showing || _drawn)
            {
                SetVerticesDirty();
            }
        }

        protected override void Paint(ShapeBrush brush, float width)
        {
            _drawn = Showing;
            if (!_drawn)
            {
                return;
            }
            _act.Paint(brush, width, Time.unscaledTime - _at, _seconds, new AlertAct.Look
            {
                Title = _title,
                Accent = _accent,
                Y = _y,
                Flash = AccessibilitySettings.Current.Flash01,
            });
        }
    }
}
