using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.DebugTools
{
    /// <summary>
    /// オフラインのキャラクターの選択（F3。docs/13 T5-5）で切り替えたとき、画面の中央にキャラクターのロゴと名前を少しの間出す
    /// （docs/13 T5-8。オンラインの選択は待機所に出す）。最初のキャラクターでは出さない。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class CharacterSwitchBanner : MonoBehaviour
    {
        private const float ShowSeconds = 1.6f;
        private const float FadeSeconds = 0.4f;
        // 札の大きさと、ロゴを置く左の色の面の幅（高さ 1080 の画面で）。
        private const float Width = 640f;
        private const float Height = 104f;
        private const float Block = 132f;
        private const float LogoSize = 84f;

        [SerializeField] private SimulationRunner _runner;

        private CharacterConfigAsset _shown;
        private float _changedAt = float.NegativeInfinity;

        /// <summary>今出しているキャラクター（出していなければ null。テスト用）。</summary>
        public CharacterConfigAsset Showing => Time.time - _changedAt < ShowSeconds ? _shown : null;

        private void Awake()
        {
            if (_runner == null)
            {
                Debug.LogError($"{name}: SimulationRunner が設定されていません", this);
                enabled = false;
            }
        }

        private void Update()
        {
            CharacterConfigAsset current = _runner.PlayerCharacter;
            if (current == _shown)
            {
                return;
            }
            if (_shown != null)
            {
                _changedAt = Time.time;
            }
            _shown = current;
        }

        private void OnGUI()
        {
            CharacterConfigAsset character = Showing;
            if (character == null || !HudCanvas.Painting)
            {
                return;
            }
            float elapsed = Time.time - _changedAt;
            float leave = UiEase.InCubic(UiEase.Span(elapsed, ShowSeconds - FadeSeconds, FadeSeconds));
            float shown = UiEase.Expo(elapsed / 0.3f);
            float unit = HudScale.Factor;
            // 札が左から入り、去るときは右へ抜ける。左の色の面にロゴ、右に名前。
            var plate = new Rect((Screen.width - Width * unit) * 0.5f + (-90f * (1f - shown) + 160f * leave) * unit, Screen.height * 0.3f - Height * 0.5f * unit, Width * unit, Height * unit);
            float alpha = UiEase.Clamp01(shown * 2f) * (1f - leave);
            Color theme = character.ThemeColor;
            HudPlate.Ink(plate, theme, alpha, 0.16f, 6f * unit);
            HudPlate.Slab(new Rect(plate.x + 6f * unit, plate.y, (Block + 6f) * unit, plate.height - 6f * unit), theme, alpha);
            if (character.Logo != null)
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                float size = LogoSize * unit;
                GUI.DrawTexture(new Rect(plate.x + (6f + Block * 0.5f + 3f) * unit - size * 0.5f, plate.center.y - 3f * unit - size * 0.5f, size, size), character.Logo, ScaleMode.ScaleToFit);
                GUI.color = previous;
            }
            HudCanvas.Begin(new Vector2(plate.x + (Block + 30f) * unit, plate.center.y - 3f * unit));
            HudCanvas.Text(character.DisplayName, 0f, -13f * unit, 26f * unit, 0f, new Color(1f, 1f, 1f, alpha), (Width - Block - 80f) * unit, 0.03f);
            HudCanvas.End();
        }
    }
}
