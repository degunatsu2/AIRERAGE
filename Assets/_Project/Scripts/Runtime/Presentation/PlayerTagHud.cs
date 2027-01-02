using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ローカル対戦の頭上の札（ユーザーの要望、2026-10-22: 全員が入るカメラでは自分のキャラクターを見失いやすい）。キャラクターの頭の上に、
    /// プレイヤーの色の札（HeadBlade。docs/15 6.84）と、プレイヤーの番号（ISimulationFeed.LabelOf。P1・CPU2 など）を出す。ローカル対戦のシーンに置く。
    /// チーム対戦では札をチームの色にする（ISimulationFeed.ColorOf）。ネットワーク対戦のシーンでは、チーム対戦の間だけ出す（_teamMatchesOnly。
    /// 敵と味方を見分ける。T9-6）。
    /// 撃破されて復帰を待つ間と、抜けた人には出さない。位置は表示の箱（CharacterView。補間した位置）に合わせる。状態を読むだけで、書き換えない。
    /// 近い人どうしで重なる札は、右の所持コインと上の連鎖ごと上へ積み（LabelStack）、だれの札か分かるように頭まで線を引く。
    /// </summary>
    public sealed class PlayerTagHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（LocalMatchRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("キャラクターの表示（番号の順。頭の位置に使う）")]
        [SerializeField] private CharacterView[] _views = new CharacterView[0];
        [Tooltip("画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("頭の上から札の下の端までの高さ（m）")]
        [SerializeField] private float _headGap = 0.45f;
        [Tooltip("札の高さ（高さ 1080 の画面の点）と、文字の左右の余白（点）")]
        [SerializeField] private float _height = 30f;
        [SerializeField] private float _padding = 10f;
        [Tooltip("チーム対戦の間だけ出す（ネットワーク対戦のシーン）")]
        [SerializeField] private bool _teamMatchesOnly;

        // 積んだ札から頭までの線の太さと、線を引き始める高さ（画素）。
        private const float StemWidth = 3f;
        private const float StemFrom = 4f;

        // 文字の間（英大文字の高さに対する割合）と、札の下の三角のために空ける高さ（点）。
        private const float LetterGap = 0.03f;
        private const float PointRoom = 4f;

        private readonly LabelStack _stack = new LabelStack();
        private ISimulationFeed _feed;
        private HudSheet[] _sheets = new HudSheet[0];

        // 札の右（所持コイン）と上（連鎖）に並ぶ物の大きさ（画素。CoinHud が知らせる）。
        private Vector2[] _beside = new Vector2[0];

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
                return;
            }
            if (_camera == null)
            {
                Debug.LogError($"{name}: カメラが設定されていません", this);
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            foreach (HudSheet sheet in _sheets)
            {
                sheet.Dispose();
            }
        }

        /// <summary>キャラクター index の札の右に right、上に above の画素だけ、一緒に並ぶ物があることを知らせる（CoinHud がフレームごとに呼ぶ）。</summary>
        public void Reserve(int index, float right, float above)
        {
            if (index >= _beside.Length)
            {
                System.Array.Resize(ref _beside, index + 1);
            }
            _beside[index] = new Vector2(right, above);
        }

        /// <summary>キャラクター index の札を出すなら true と、画面の位置（GUI の座標。積んだ後）・文字・枠の色（CoinHud とテスト用）。</summary>
        public bool TryGetTag(int index, out Rect rect, out string label, out Color color)
        {
            if (!TryGetOwn(index, out rect, out label, out color))
            {
                return false;
            }
            rect.y -= _stack.LiftOf(index);
            return true;
        }

        // 積む前の札（頭のすぐ上）。
        private bool TryGetOwn(int index, out Rect rect, out string label, out Color color)
        {
            rect = default;
            label = null;
            color = default;
            if (_feed == null || index < 0 || index >= _feed.CharacterCount || index >= _views.Length || _views[index] == null)
            {
                return false;
            }
            CharacterState state = _feed.GetState(index);
            if (state.Combat.IsWaitingToRespawn || state.Combat.HasLeft || (_teamMatchesOnly && state.Combat.Team == 0))
            {
                return false;
            }
            float halfHeight = _feed.GetConfig(index).Movement.HalfHeight;
            Vector3 body = _views[index].transform.position;
            if (state.Combat.InvisibleTicksLeft > 0)
            {
                // 透明の間（THIEF の E）は、分身の上に出す（分身がいなければ出さない）。
                if (!_views[index].ShowingClone)
                {
                    return false;
                }
                body = _views[index].ClonePosition;
            }
            Vector3 head = body + Vector3.up * (halfHeight + _headGap);
            Vector3 screen = _camera.WorldToScreenPoint(head);
            if (screen.z <= 0f)
            {
                return false;
            }
            label = _feed.LabelOf(index);
            color = _feed.ColorOf(index);
            // 幅は字の形から決める（日本語の名前は文字の数から。GUI の関数は OnGUI の中でしか使えないため。テストからも呼ぶ）。
            float scale = HudScale.World;
            float letter = _height * HeadBlade.Letter;
            float text = HudCanvas.IsPlain(label) ? ShapeBrush.Width(label, letter, LetterGap) : label.Length * letter * 1.4f;
            float width = Mathf.Max(_height * 1.6f, text + _padding * 2f + _height * HeadBlade.Lean) * scale;
            float bottom = Screen.height - screen.y;
            rect = new Rect(screen.x - width * 0.5f, bottom - _height * scale, width, _height * scale);
            return true;
        }

        private void LateUpdate()
        {
            int count = _feed.CharacterCount;
            bool any = false;
            _stack.Begin(count);
            for (int i = 0; i < count; i++)
            {
                if (TryGetOwn(i, out Rect rect, out _, out _))
                {
                    any = true;
                    Vector2 beside = i < _beside.Length ? _beside[i] : Vector2.zero;
                    _stack.Add(i, Rect.MinMaxRect(rect.x, rect.y - beside.y, rect.xMax + beside.x, rect.yMax));
                }
            }
            _stack.Arrange(Time.deltaTime);
            if (any)
            {
                // 頭の上のほかの言葉（PARRY! など）が札に隠れない高さへ上がり、ゲージの名前が札に重ならないように。
                HeadLabels.MarkTags();
                for (int k = 0; k < _stack.Count; k++)
                {
                    HeadLabels.Take(_stack.ShownAt(k));
                }
            }
        }

        private void OnGUI()
        {
            // 試合の始まりの演出の間は出さない（演出の後に、ほかの試合中の表示と一緒にフェードインする。HudFade.Reveal。2026-11-18）。
            if (!HudFade.Revealed)
            {
                return;
            }
            if (_feed == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (_sheets.Length != _feed.CharacterCount)
            {
                OnDestroy();
                _sheets = new HudSheet[_feed.CharacterCount];
                for (int i = 0; i < _sheets.Length; i++)
                {
                    _sheets[i] = new HudSheet();
                }
            }
            float scale = HudScale.World;
            // 積んだ札から頭までの線は、どの札よりも後ろに。
            for (int i = 0; i < _feed.CharacterCount; i++)
            {
                float lift = _stack.LiftOf(i);
                if (lift > StemFrom && TryGetTag(i, out Rect rect, out _, out Color color) && HudFade.ShowsLabelAt(rect.center))
                {
                    ShapeBrush b = HudCanvas.Begin(new Vector2(rect.center.x, rect.yMax));
                    b.Rect(0f, -lift * 0.5f, (StemWidth + 3f) * scale, lift, Skin.Ink);
                    b.Rect(0f, -lift * 0.5f, StemWidth * scale, lift, color);
                    HudCanvas.End();
                }
            }
            for (int i = 0; i < _feed.CharacterCount; i++)
            {
                if (!TryGetTag(i, out Rect rect, out string label, out Color color) || !HudFade.ShowsLabelAt(rect.center))
                {
                    continue;
                }
                // 下の三角と影の分だけ、札の面を場所より低くする。
                float height = rect.height - PointRoom * scale;
                if (HudCanvas.Begin(_sheets[i], new HudKey().Add(label).Add(color).Add(rect.width).Add(height), new Vector2(rect.center.x, rect.y + height * 0.5f), out ShapeBrush b))
                {
                    HeadBlade.Tag(b, rect.width, height, color);
                    float letter = height * HeadBlade.Letter;
                    HudCanvas.Text(label, 0f, -letter * 0.5f, letter, 0.5f, Skin.On(color), rect.width - _padding * scale, LetterGap);
                }
                HudCanvas.End();
            }
        }
    }
}
