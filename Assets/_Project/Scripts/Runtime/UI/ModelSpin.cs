using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 舞台の 3D モデル（SelectModelStage）を横に回して見る（ショップの色のページ。docs/15 6.85）: 絵の上でドラッグするか、ゲームパッドの右スティックを
    /// 左右に倒す。絵を出す RawImage に付ける（ドラッグを受けるため、raycastTarget を入れておく）。
    /// </summary>
    public sealed class ModelSpin : MonoBehaviour, IDragHandler
    {
        // ドラッグで回る角度（画面の 1 ピクセルあたり。1080 の高さで）と、スティックを倒しきったときに 1 秒で回る角度。
        private const float DegreesPerPixel = 0.45f;
        private const float StickDegrees = 200f;
        private const float DeadZone = 0.2f;

        [SerializeField] private SelectModelStage _stage;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(SelectModelStage stage)
        {
            _stage = stage;
        }

        public void OnDrag(PointerEventData eventData)
        {
            Turn(-eventData.delta.x * DegreesPerPixel * 1080f / Mathf.Max(1, Screen.height));
        }

        private void Update()
        {
            Gamepad pad = Gamepad.current;
            float x = pad != null ? pad.rightStick.x.ReadValue() : 0f;
            if (Mathf.Abs(x) > DeadZone)
            {
                Turn(-x * StickDegrees * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            }
        }

        private void Turn(float degrees)
        {
            if (_stage != null && _stage.Shown)
            {
                _stage.Spin = Mathf.Repeat(_stage.Spin + degrees, 360f);
            }
        }
    }
}
