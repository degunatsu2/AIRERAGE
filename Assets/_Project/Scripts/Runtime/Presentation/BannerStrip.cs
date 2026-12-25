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
        // 右上の順位の札と王冠が使う幅（画素。HUD SIZE が 100% のとき）。題は、左右とも同じだけ空けた真ん中に収める。
        private const float ScoreboardWidth = 374f;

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
                _layer = ActLayer.Create(owner, "NoticeBand", -1);
            }
            _look = new AlertAct.Look
            {
                Title = title, Accent = color, Rainbow = rainbow, Y = (0.5f - height) * 1080f, HitEvery = hitEvery, Hits = hits,
                Flash = AccessibilitySettings.Current.Flash01,
                Free = (Screen.width - 2f * ScoreboardWidth * HudScale.Factor) * 1080f / Screen.height,
            };
            _age = age;
            _seconds = seconds;
            _shownFrame = Time.frameCount;
            _layer.Draw(_paint);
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
            float unit = Screen.height / 1080f;
            float centerY = Screen.height * 0.5f - _look.Y * unit;
            bool drawn = DecisionAct.CanDraw(_look.Title);
            Matrix4x4 matrix = GUI.matrix;
            Color previous = GUI.color;
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(Screen.width * 0.5f, centerY, 0f), Quaternion.Euler(0f, 0f, -AlertAct.Tilt), new Vector3(unit, unit, 1f));
            float slide = AlertAct.Slide(_age, _seconds, Screen.width / unit);
            if (!drawn)
            {
                Color title = Color.Lerp(_look.Accent, Color.white, 0.25f);
                title.a = alpha;
                GuidePlate.DrawText(new Rect(-900f + slide, -50f, 1800f, 66f), _look.Title, _title, title);
            }
            if (!string.IsNullOrEmpty(sub))
            {
                GuidePlate.DrawText(new Rect(-900f + slide * 0.4f, 14f, 1800f, 28f), sub, _sub, new Color(1f, 1f, 1f, alpha));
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
