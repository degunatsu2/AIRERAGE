using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// リプレイのカメラ（docs/23_quality_up_plan.md T10-10）。ステージ全体（ローカル対戦と同じ。SharedCamera.WholeStage）か、1 人を追う
    /// （ネットワーク対戦のいつものカメラの距離）。追う人は IReplayFeed.FollowTarget（Tab ／ Y と数字のキー）。追うときはマウスのホイールで
    /// 寄り引きできる。切り替えたときは、位置と距離をなめらかに移す（ぱっと飛ばない）。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class ReplayCamera : MonoBehaviour
    {
        [Tooltip("状態を読む相手（ReplayRunner。ISimulationFeed・IReplayFeed・ILocalAimSource）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("距離を変える Cinemachine の構図")]
        [SerializeField] private CinemachinePositionComposer _composer;
        [Tooltip("カメラが向く点")]
        [SerializeField] private Transform _target;
        [Tooltip("画角と縦横比を読むカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("1 人を追うときの初めの距離（m。ネットワーク対戦のいつものカメラと同じ）【仮】")]
        [SerializeField] private float _followDistance = 30f;
        [Tooltip("1 人を追うときの距離の範囲（m。ホイールで変える）【仮】")]
        [SerializeField] private Vector2 _followDistanceRange = new Vector2(12f, 60f);
        [Tooltip("撃破の範囲から内側へ縮める幅（m。ステージ全体のとき）【仮】")]
        [SerializeField] private float _edgeInset = 1f;
        [Tooltip("撃破の範囲がないときに映す、原点の周りの範囲の半分の大きさ（m）【仮】")]
        [SerializeField] private Vector2 _fallbackHalfSize = new Vector2(64f, 40f);
        [Tooltip("位置と距離が目標に近づく速さ（1/秒。大きいほど速い）【仮】")]
        [SerializeField] private float _smoothing = 6f;

        private ISimulationFeed _feed;
        private IReplayFeed _replay;
        private ILocalAimSource _local;
        private Vector3 _position;
        private float _distance;
        private float _zoom;
        private bool _placed;

        /// <summary>今の距離（m。テスト用）。</summary>
        public float Distance => _distance;

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _replay = _source as IReplayFeed;
            _local = _source as ILocalAimSource;
            if (_feed == null || _replay == null || _composer == null || _target == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed・IReplayFeed）・構図・向く点・カメラのどれかが設定されていません", this);
                enabled = false;
                return;
            }
            // 位置はこちらでなめらかに動かすので、Cinemachine の追従の減衰は使わない。
            _composer.Damping = Vector3.zero;
            _zoom = _followDistance;
        }

        private void LateUpdate()
        {
            Goal(out Vector3 position, out float distance);
            if (!_placed)
            {
                _position = position;
                _distance = distance;
                _placed = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-_smoothing * Time.unscaledDeltaTime);
                _position = Vector3.Lerp(_position, position, k);
                _distance = Mathf.Lerp(_distance, distance, k);
            }
            _target.position = _position;
            _composer.CameraDistance = _distance;
        }

        // 目標の位置と距離（ステージ全体か、追う人）。
        private void Goal(out Vector3 position, out float distance)
        {
            int follow = _replay.FollowTarget;
            if (follow >= 0 && follow < _feed.CharacterCount)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && _replay.ControlsActive)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        _zoom = Mathf.Clamp(_zoom * (scroll > 0f ? 0.9f : 1.1f), _followDistanceRange.x, _followDistanceRange.y);
                    }
                }
                CharacterState state = _feed.GetState(follow);
                position = new Vector3(state.Position.X, state.Position.Y, 0f);
                distance = _zoom;
                return;
            }
            SharedCamera.WholeStage(_local != null ? _local.Bounds : null, _edgeInset, _fallbackHalfSize, out Vector2 center, out Vector2 half);
            position = new Vector3(center.x, center.y, 0f);
            distance = SharedCamera.RequiredDistance(half, _camera.fieldOfView, _camera.aspect);
        }
    }
}
