using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 操作の説明の機器の切り替え（U-8。docs/23 T10-4）: 最後にボタンを押した機器（キーボードとマウス ／ ゲームパッド）を覚えて、操作の説明の
    /// 「キー ／ ボタン」の組を、その機器の方だけにする（「Enter ／ A: 決定」→ キーボードなら「Enter: 決定」、ゲームパッドなら「A: 決定」）。
    /// オプションの BUTTON PROMPTS で KEYBOARD ／ GAMEPAD に決めることもできる（AccessibilitySettings.Prompts）。
    /// 手本: Android のゲームコントローラーの指針（機器を替えたら、説明の絵と文を設定を開かずにすぐ切り替える）、多くの PC のゲームの
    /// 「最後に触った機器」の切り替え。スティックを倒しただけでは切り替えない（ボタンを押したとき。触れただけで説明がちらつかないように）。
    /// - 組の見分け方: 左がキーボードのキーの名前（Enter・Esc・F1・英字 1 文字・矢印など）、右がゲームパッドのボタンの名前（A・B・X・Y・
    ///   LB・RB・LT・RT・START・SELECT など）の組だけを入れ替える（「個人戦 ／ チーム対戦」のような組は変えない）。
    /// - 見た目だけ（試合の入力と結果には関わらない）。
    /// </summary>
    public static class InputPrompts
    {
        private static readonly HashSet<string> PadNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "L1", "R1", "L2", "R2", "L3", "R3", "START", "SELECT", "MENU", "VIEW",
            "D-PAD", "DPAD", "十字キー", "LS", "RS",
        };

        // キーボードの側（1 つ以上の語。英字 1 文字・名前・矢印と < > ）とゲームパッドの側（1 つ以上の語）の組。区切りは「 / 」か「 ／ 」。
        private const string KeyWord = @"(?:Enter|ENTER|Esc|ESC|Tab|TAB|Space|SPACE|Shift|SHIFT|Backspace|BACKSPACE|Del|DEL|F[0-9]{1,2}|Drag|ドラッグ|[A-Z]|[←→↑↓<>])";
        private const string PadWord = @"(?:[A-Za-z0-9\-]+|十字キー)";
        private static readonly Regex Pair = new Regex(
            @"(?<![A-Za-z0-9])(?<key>" + KeyWord + @"(?: " + KeyWord + @")*)\s*[/／]\s*(?<pad>" + PadWord + @"(?: " + PadWord + @")*)(?![A-Za-z0-9])",
            RegexOptions.CultureInvariant);

        private static PromptDevice _lastUsed = PromptDevice.Keyboard;
        private static bool _listening;
        private static IDisposable _subscription;

        /// <summary>今出す機器（設定が AUTO なら最後にボタンを押した機器。初めはキーボード、キーボードがなくゲームパッドだけならゲームパッド）。</summary>
        public static PromptDevice Active
        {
            get
            {
                PromptDevice chosen = AccessibilitySettings.Current.Prompts;
                if (chosen != PromptDevice.Auto)
                {
                    return chosen;
                }
                EnsureListening();
                return _lastUsed;
            }
        }

        /// <summary>最後にボタンを押した機器（テスト用に変えられる）。</summary>
        public static PromptDevice LastUsed
        {
            get => _lastUsed;
            set => _lastUsed = value == PromptDevice.Gamepad ? PromptDevice.Gamepad : PromptDevice.Keyboard;
        }

        /// <summary>text の「キー ／ ボタン」の組を、今の機器の方だけにする。</summary>
        public static string Resolve(string text)
        {
            return Resolve(text, Active);
        }

        /// <summary>text の「キー ／ ボタン」の組を、device の方だけにする（AUTO なら組のまま）。</summary>
        public static string Resolve(string text, PromptDevice device)
        {
            if (string.IsNullOrEmpty(text) || device == PromptDevice.Auto)
            {
                return text ?? string.Empty;
            }
            return Pair.Replace(text, match =>
            {
                string pad = match.Groups["pad"].Value;
                if (!AllPadNames(pad))
                {
                    return match.Value;
                }
                return device == PromptDevice.Gamepad ? pad : match.Groups["key"].Value;
            });
        }

        // 右の側がすべてゲームパッドのボタンの名前か。
        private static bool AllPadNames(string pad)
        {
            foreach (string word in pad.Split(' '))
            {
                if (word.Length > 0 && !PadNames.Contains(word))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>キーボードの名前 key とゲームパッドの名前 pad のうち、今の機器の方。</summary>
        public static string Pick(string key, string pad)
        {
            return Active == PromptDevice.Gamepad ? pad : key;
        }

        private static void EnsureListening()
        {
            if (_listening || !Application.isPlaying)
            {
                return;
            }
            _listening = true;
            if (Keyboard.current == null && Gamepad.current != null)
            {
                _lastUsed = PromptDevice.Gamepad;
            }
            _subscription = InputSystem.onAnyButtonPress.Call(OnPress);
        }

        private static void OnPress(InputControl control)
        {
            InputDevice device = control.device;
            if (device is Gamepad)
            {
                _lastUsed = PromptDevice.Gamepad;
            }
            else if (device is Keyboard || device is Mouse)
            {
                _lastUsed = PromptDevice.Keyboard;
            }
        }

        // ドメインの再読み込みなしで再生を始めたときに、前の再生の購読を残さない。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            _subscription?.Dispose();
            _subscription = null;
            _listening = false;
            _lastUsed = PromptDevice.Keyboard;
        }
    }
}
