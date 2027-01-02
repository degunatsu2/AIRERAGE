using System;
using Airerage.Core.Common;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 大事な物（拠点・ホットエリア・100 枚のコイン）が現れる前後の演出（<see cref="AppearAct"/>）と音を出す部品（docs/15 6.80）。
    /// 現れるティックは前もって分かるので、持ち主が「現れるまで（現れてから）何ティックか」を毎フレーム渡すと、
    /// 吸い込む音の山が現れる瞬間に重なるように、音は <see cref="SoundLead"/> 秒前に鳴らす（音と絵の時刻は同じ時計で決まる）。
    /// </summary>
    public sealed class AppearSignal
    {
        /// <summary>音 Appear を鳴らすのは、現れる何秒前か（音の始まりから山まで。tools/audio の appear）。</summary>
        public const float SoundLead = 0.42f;

        // 時計のずれを直す幅（秒）。これより離れたら、渡された時刻に合わせ直す（一時停止・試合の始め直し・途中からの観戦）。
        private const float Drift = 0.06f;

        private readonly Component _owner;
        private readonly Action<ShapeBrush, float> _paint;
        private readonly AppearAct _act = new AppearAct();
        private ActLayer _layer;
        private Camera _camera;
        private float _clock;
        private bool _running;
        private Vector3 _world;
        private float _radius;
        private int _seed;
        private Color _color;
        private bool _rainbow;
        private Vector3 _leftWorld;
        private float _leftAt = float.NegativeInfinity;

        public AppearSignal(Component owner)
        {
            _owner = owner;
            _paint = Paint;
        }

        /// <summary>音を鳴らした回数と、今、演出を出しているか（テスト用）。</summary>
        public int SoundCount { get; private set; }
        public bool Running => _running;

        /// <summary>現れてからの秒（前は負。出していなければ意味がない。テスト用）。</summary>
        public float Clock => _clock;

        /// <summary>現れる前の枠が、真ん中から上下にどこまで届くか（画素。出ていなければ 0）。場所の字を、枠のすぐ外に置くのに使う。</summary>
        public float Reach => _running && _camera != null && Locate(_world, out _, out float metre)
            ? AppearAct.FrameReach(_radius * metre, _clock) * Mathf.Max(1f, Screen.height) / ShapeGraphic.Height
            : 0f;

        /// <summary>
        /// 現れてからのティック ticks（前は負）で、world に半径 radius（m）の演出を出す。演出の範囲（前 3 秒〜後 0.8 秒）の外なら何もしない。
        /// audio が null なら音は鳴らさない（同じ瞬間に 2 つ現れるときの、片方）。
        /// </summary>
        public void Show(Camera camera, Vector3 world, float radius, int ticks, int seed, Color color, bool rainbow, GameAudio audio)
        {
            float seconds = ticks / (float)SimTime.TicksPerSecond;
            bool inside = seconds >= -AppearAct.Lead && seconds < AppearAct.Seconds && HudFade.Revealed;
            _camera = camera;
            _radius = radius;
            _color = color;
            if (!inside)
            {
                _running = false;
            }
            else
            {
                // ティックは 1/60 秒ごとなので、間のコマは時計で埋める。
                float next = _clock + Time.deltaTime;
                bool jumped = !_running || Mathf.Abs(next - seconds) > Drift;
                float before = jumped ? seconds : _clock;
                _clock = jumped ? seconds : next;
                _running = true;
                _world = world;
                _seed = seed;
                _rainbow = rainbow;
                if (audio != null && before < -SoundLead && _clock >= -SoundLead)
                {
                    SoundCount++;
                    audio.Play(SoundId.Appear);
                }
            }
            Draw();
        }

        /// <summary>world にあった物がなくなった（拠点が移った）。なくなる演出を始める。</summary>
        public void Leave(Vector3 world)
        {
            _leftWorld = world;
            _leftAt = Time.time;
        }

        private void Draw()
        {
            if (_camera == null || !HudFade.Revealed || !_running && Time.time - _leftAt >= AppearAct.LeaveSeconds)
            {
                return;
            }
            if (_layer == null)
            {
                _layer = ActLayer.Create(_owner, "Appearing", ActOrder.Appearing);
            }
            _layer.Draw(_paint);
        }

        private void Paint(ShapeBrush b, float width)
        {
            if (Time.time - _leftAt < AppearAct.LeaveSeconds && Locate(_leftWorld, out Vector2 left, out float leftMetre))
            {
                _act.PaintLeave(b, left, _radius * leftMetre, Time.time - _leftAt, _color);
            }
            if (_running && Locate(_world, out Vector2 at, out float metre))
            {
                _act.Paint(b, at, _radius * metre, _clock, _seed, _color, _rainbow, AccessibilitySettings.Current.Flash01);
            }
        }

        // world の画面での位置と、1m の大きさ（描く座標）。カメラの後ろなら false。
        private bool Locate(Vector3 world, out Vector2 at, out float metre)
        {
            Vector3 screen = _camera.WorldToScreenPoint(world);
            at = ActLayer.FromScreen(screen);
            metre = Mathf.Abs(ActLayer.FromScreen(_camera.WorldToScreenPoint(world + _camera.transform.up)).y - at.y);
            return screen.z > 0f;
        }
    }
}
