using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 必殺技を出した瞬間の演出（docs/13_character_plan.md T5-3、T5-4）: 画面を暗くし、出した人の周りだけを菱形の窓で明るく残して、技の名前の帯を
    /// 出す（SuperAct。2026-12-25 に、丸いスポットライトから作り直した。docs/15 6.80）。だれが出しても出す（オンラインではほかのプレイヤーも）。
    /// 表示だけの演出で、シミュレーションは止めない（必殺技のためのあいだ、出した人がその場で止まる）。
    /// ほかの表示（タイマー、右上の表など）より奥に描く（ActLayer）。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class SuperFlashHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("出した人の位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("いちばん暗いときの暗さ（0〜1）")]
        [SerializeField] private float _darkness = 0.6f;

        private ISimulationFeed _feed;
        private ActionState[] _previous = new ActionState[0];
        private readonly SuperAct _act = new SuperAct();
        private ActLayer _layer;
        private System.Action<ShapeBrush, float> _paint;
        private GUIStyle _name;
        private int _target = -1;
        private float _startedAt = -10f;
        private Vector2 _at;
        // 技の名前の帯を出しているか（同じ高さにお知らせの帯が出たら false。次の必殺技でまた true）。
        private bool _named = true;
        private string _move = string.Empty;

        /// <summary>暗転した回数（テスト用）。</summary>
        public int FlashCount { get; private set; }

        /// <summary>今暗転しているか。</summary>
        public bool IsFlashing => _target >= 0 && Time.time - _startedAt < SuperAct.Seconds;

        /// <summary>最後に暗転させたキャラクターの番号（なければ -1）。</summary>
        public int LastTarget => _target;

        /// <summary>帯に出す技の名前（英語の正式な名前。なければ、技の札の短い名前）。</summary>
        public string MoveName => _move;

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
                return;
            }
            _layer = ActLayer.Create(this, "SuperActs", ActOrder.Super);
            _paint = Paint;
        }

        private void Update()
        {
            Watch();
            if (!IsFlashing || _camera == null || _target >= _feed.CharacterCount)
            {
                return;
            }
            CharacterState state = _feed.GetState(_target);
            Vector3 p = _camera.WorldToScreenPoint(new Vector3(state.Position.X, state.Position.Y, 0f));
            if (p.z > 0f)
            {
                _at = ActLayer.FromScreen(p);
                _layer.Draw(_paint);
                if (_named && SuperAct.TryGetBand(Time.time - _startedAt, out float half))
                {
                    float unit = Screen.height / ShapeGraphic.Height;
                    var band = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - SuperAct.BandY(_at) * unit);
                    var edge = new Vector2(0f, half * unit);
                    // 同じ高さにお知らせの帯（100 枚のコインなど）が出ていたら、名前の帯は出さない（お知らせが先。途中から出し直しもしない）。
                    _named = !HudFade.InNotice(band) && !HudFade.InNotice(band - edge) && !HudFade.InNotice(band + edge);
                    if (_named)
                    {
                        // 名前の帯と、その上の出した人の札に重なる、頭上の札・ゲージの名前を隠す。
                        HudFade.CoverLabels(band - new Vector2(0f, 16f * unit), Screen.width * 0.499f, (half + 28f) * unit, SuperAct.BandTilt);
                    }
                }
            }
        }

        private void Watch()
        {
            int count = _feed.CharacterCount;
            if (_previous.Length != count)
            {
                _previous = new ActionState[count];
                for (int i = 0; i < count; i++)
                {
                    _previous[i] = _feed.GetState(i).Action;
                }
                return;
            }
            for (int i = 0; i < count; i++)
            {
                ActionState now = _feed.GetState(i).Action;
                ActionState before = _previous[i];
                // バンクハイスト（THIEF の R）は暗転しない（こっそり始める。ユーザーの案）。
                bool super = now.Kind == ActionKind.Attack && now.Attack == AttackSlot.Super
                    && _feed.GetConfig(i).Combat.Super.Effect != Airerage.Core.Skills.SkillEffect.BankHeist;
                bool wasSuper = before.Kind == ActionKind.Attack && before.Attack == AttackSlot.Super;
                if (super && (!wasSuper || now.Ticks < before.Ticks))
                {
                    _target = i;
                    _startedAt = Time.time;
                    _named = true;
                    FlashCount++;
                    CharacterConfigAsset character = _feed.CharacterOf(i);
                    SkillText text = character != null ? character.TextOf(AttackSlot.Super) : null;
                    _move = (text != null && !string.IsNullOrEmpty(text.NameEn) ? text.NameEn : _feed.GetConfig(i).Combat.Super.Name ?? string.Empty)
                        .ToUpperInvariant();
                }
                _previous[i] = now;
            }
        }

        private void Paint(ShapeBrush b, float width)
        {
            CharacterConfigAsset character = _feed.CharacterOf(_target);
            // 暗転の強さ（A-6。docs/23 T10-4。光の点滅を弱めても、だれが必殺技を出したかは分かる濃さを残す）。
            float flash = AccessibilitySettings.Current.Flash01;
            _act.Flash = flash;
            _act.ShowsName = _named;
            // 帯が上に出るときは、名前の終わりが右上の順位の札に隠れない幅に収める。
            _act.Free = SuperAct.BandY(_at) > 0f ? BannerStrip.FreeWidth : 0f;
            _act.Paint(b, width, _at, Time.time - _startedAt, _move, character != null ? character.ThemeColor : _feed.ColorOf(_target), _darkness * Mathf.Lerp(0.55f, 1f, flash), FlashCount * 13);
        }

        // 出した人の名前（帯の上の小さな札。日本語も出るので字体で描く）。
        private void OnGUI()
        {
            if (!IsFlashing || !_named || _target >= _feed.CharacterCount)
            {
                return;
            }
            float unit = Screen.height / ShapeGraphic.Height;
            if (_name == null)
            {
                _name = TextFlash.Style(24, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            _name.fontSize = Mathf.RoundToInt(24f * unit);
            float show = SuperAct.LabelAlpha(Time.time - _startedAt);
            float y = Screen.height * 0.5f - (SuperAct.BandY(_at) + 92f) * unit;
            SlantLabel.Draw(new Vector2(Screen.width * 0.5f, y), 0.5f, 36f * unit, _feed.LabelOf(_target), _name, _feed.ColorOf(_target), show);
        }
    }
}
