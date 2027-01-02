using System;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の途中に画面を横切る知らせの帯（ユーザーの選択、2026-10-14。お知らせの案 B）: 100 枚のコインの予告（NoticeHud）とミッション
    /// （MissionHud）で使う。帯と英字の題は図形で描き（<see cref="AlertAct"/>。docs/15 6.80）、説明の文と、字の形がない題（日本語）は OnGUI で重ねる。
    /// 持ち主が Update で毎フレーム <see cref="Show"/>、OnGUI で <see cref="DrawText"/> を呼ぶ（呼ばないフレームは消える）。
    /// </summary>
    public sealed class BannerStrip
    {
        // 右上の順位の札と王冠が使う幅（画素。HUD SIZE が 100% のとき）。
        private const float ScoreboardWidth = 374f;

        /// <summary>画面を横切る帯の題が、右上の順位の札に隠れない幅（描く座標）。左右とも同じだけ空けた真ん中。必殺技の帯（SuperFlashHud）と共通。</summary>
        public static float FreeWidth => (Screen.width - 2f * ScoreboardWidth * HudScale.Factor) * ShapeGraphic.Height / Screen.height;

        private readonly AlertAct _act = new AlertAct();
        private readonly Action<ShapeBrush, float> _paint;
        private ActLayer _layer;
        private AlertAct.Look _look;
        private float _age;
        private float _seconds = 1f;
        private int _shownFrame = -1;
        private GUIStyle _title;
        private GUIStyle _sub;

        public BannerStrip()
        {
            _paint = (brush, width) => _act.Paint(brush, width, _age, _seconds, _look);
        }

        /// <summary>
        /// このフレームの帯。age は出してからの秒、seconds は出しておく長さ、height は帯の真ん中の高さ（画面の上からの割合）。hitEvery と hits は、
        /// 警報の音の打音の間隔（秒。0 なら合わせない）と数。
        /// </summary>
        public void Show(Component owner, string title, Color color, bool rainbow, float age, float seconds, float height, float hitEvery = 0f, int hits = 0)
        {
            if (_layer == null)
            {
                _layer = ActLayer.Create(owner, "NoticeBand", ActOrder.NoticeBand);
            }
            _look = new AlertAct.Look
            {
                Title = title, Accent = color, Rainbow = rainbow, Y = (0.5f - height) * 1080f, HitEvery = hitEvery, Hits = hits,
                Flash = AccessibilitySettings.Current.Flash01,
                Free = FreeWidth,
            };
            _age = age;
            _seconds = seconds;
            _shownFrame = Time.frameCount;
            _layer.Draw(_paint);
            if (AlertAct.IsOpen(age, seconds))
            {
                float unit = Screen.height / 1080f;
                HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * height), Screen.width, (AlertAct.Half + 14f) * unit, AlertAct.Tilt);
            }
        }

        /// <summary>このフレームの帯に重ねる文字（OnGUI。Show を呼んだフレームだけ描く）。</summary>
        public void DrawText(string sub)
        {
            if (_shownFrame != Time.frameCount || _age < 0f || _age >= _seconds)
            {
                return;
            }
            float alpha = AlertAct.Hold(_age, _seconds);
            if (alpha <= 0f)
            {
                return;
            }
            EnsureStyles();
            // 行列は帯の真ん中を軸にした傾きだけにして、文字は画面の大きさに合わせた字の大きさで描く（行列で拡大した字は、ぼける）。
            float unit = Screen.height / 1080f;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - _look.Y * unit);
            bool drawn = DecisionAct.CanDraw(_look.Title);
            Matrix4x4 matrix = GUI.matrix;
            Color previous = GUI.color;
            GUI.matrix = matrix * HudScale.Around(center, 1f, -AlertAct.Tilt);
            float slide = AlertAct.Slide(_age, _seconds, Screen.width);
            if (!drawn)
            {
                Color title = Color.Lerp(_look.Accent, Color.white, 0.25f);
                title.a = alpha;
                _title.fontSize = Mathf.RoundToInt(50f * unit);
                GuidePlate.DrawText(new Rect(slide, center.y - 50f * unit, Screen.width, 66f * unit), _look.Title, _title, title);
            }
            if (!string.IsNullOrEmpty(sub))
            {
                _sub.fontSize = Mathf.RoundToInt(22f * unit);
                GuidePlate.DrawText(new Rect(slide * 0.4f, center.y + 17f * unit, Screen.width, 28f * unit), sub, _sub, new Color(1f, 1f, 1f, alpha));
            }
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        private void EnsureStyles()
        {
            if (_title != null)
            {
                return;
            }
            _title = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 50, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            _sub = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            _title.normal.textColor = Color.white;
            _sub.normal.textColor = Color.white;
        }
    }
}
