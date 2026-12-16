using System;
using UnityEngine;

namespace Airerage.Runtime.Settings
{
    /// <summary>色覚の補正（A-5）: 人とチームの色を、見分けにくい色の組から見分けやすい組へ入れ替える。</summary>
    public enum ColorVisionMode
    {
        /// <summary>入れ替えない。</summary>
        Off = 0,

        /// <summary>赤と緑が見分けにくい（1 型・2 型。P 型・D 型）。</summary>
        RedGreen = 1,

        /// <summary>青と黄が見分けにくい（3 型。T 型）。</summary>
        BlueYellow = 2,
    }

    /// <summary>操作の説明とキーの表示（U-8）。</summary>
    public enum PromptDevice
    {
        /// <summary>最後に触った機器（キーボードとマウス ／ ゲームパッド）に合わせて切り替える。</summary>
        Auto = 0,
        Keyboard = 1,
        Gamepad = 2,
    }

    /// <summary>
    /// 遊びやすさの設定（docs/23 T10-4）: A-5 色覚の補正、A-6 画面の揺れ・光の点滅の強さ、A-7 試合の表示の大きさ、U-8 操作の説明の機器、
    /// U-7 ミニマップ（docs/23 T10-17）。
    /// どれも見た目だけ（シミュレーションと試合の結果には一切関わらない。ネットワーク対戦でも人ごとに違ってよい）。
    /// - 保存は PlayerPrefs（GameSettings と同じ。GENERAL の RESET TO DEFAULT では戻らない。ACCESSIBILITY のページの RESET で戻す）。
    /// - 描く処理は毎フレーム読むので、Current に読んだ値を持つ（Save で入れ替わる。保存した値を消したら読み直す）。
    /// - 初めの値は今までと同じ見え方（補正なし・揺れと光は 100%・表示は 100%・説明は機器に合わせる）。ミニマップは出す（ステージ全体を
    ///   映すカメラでは出さない。MinimapHud）。
    /// </summary>
    [Serializable]
    public sealed class AccessibilitySettings
    {
        /// <summary>揺れ・光の強さの段階（0〜10。10 が今までの強さ）。</summary>
        public const int MaxLevel = 10;

        /// <summary>試合の表示の大きさ（%）。HudSize はこの番号。</summary>
        public static readonly int[] HudSizes = { 100, 115, 130, 150 };

        private const string Prefix = "Options.";
        private const string ColorVisionKey = Prefix + "ColorVision";
        private const string ShakeKey = Prefix + "Shake";
        private const string FlashKey = Prefix + "Flash";
        private const string HudSizeKey = Prefix + "HudSize";
        private const string PromptsKey = Prefix + "Prompts";
        private const string MinimapKey = Prefix + "Minimap";

        private static readonly string[] AllKeys = { ColorVisionKey, ShakeKey, FlashKey, HudSizeKey, PromptsKey, MinimapKey };

        private static AccessibilitySettings _current;

        public ColorVisionMode ColorVision = ColorVisionMode.Off;

        /// <summary>画面の揺れ（FATAL の空気の波の揺れと歪み）の強さ（0〜10）。</summary>
        public int Shake = MaxLevel;

        /// <summary>光の点滅（全画面の白い光・爆発と稲妻の閃光・空気の波の縁の光）の強さ（0〜10）。</summary>
        public int Flash = MaxLevel;

        /// <summary>試合の表示の大きさの番号（HudSizes）。</summary>
        public int HudSize;

        public PromptDevice Prompts = PromptDevice.Auto;

        /// <summary>試合中に画面の左上へミニマップを出すか（U-7）。</summary>
        public bool Minimap = true;

        public float Shake01 => Mathf.Clamp(Shake, 0, MaxLevel) / (float)MaxLevel;
        public float Flash01 => Mathf.Clamp(Flash, 0, MaxLevel) / (float)MaxLevel;

        /// <summary>試合の表示の倍率（1 が今までの大きさ）。</summary>
        public float HudScale => HudSizes[Mathf.Clamp(HudSize, 0, HudSizes.Length - 1)] / 100f;

        /// <summary>今の設定（描く処理が読む。保存した値を初めに 1 回だけ読む）。</summary>
        public static AccessibilitySettings Current => _current ?? (_current = Load());

        /// <summary>保存した設定を読む（保存していない項目は初めの値。範囲の外の値は直す）。</summary>
        public static AccessibilitySettings Load()
        {
            int vision = PlayerPrefs.GetInt(ColorVisionKey, (int)ColorVisionMode.Off);
            int prompts = PlayerPrefs.GetInt(PromptsKey, (int)PromptDevice.Auto);
            return new AccessibilitySettings
            {
                ColorVision = Enum.IsDefined(typeof(ColorVisionMode), vision) ? (ColorVisionMode)vision : ColorVisionMode.Off,
                Shake = Mathf.Clamp(PlayerPrefs.GetInt(ShakeKey, MaxLevel), 0, MaxLevel),
                Flash = Mathf.Clamp(PlayerPrefs.GetInt(FlashKey, MaxLevel), 0, MaxLevel),
                HudSize = Mathf.Clamp(PlayerPrefs.GetInt(HudSizeKey, 0), 0, HudSizes.Length - 1),
                Minimap = PlayerPrefs.GetInt(MinimapKey, 1) != 0,
                Prompts = Enum.IsDefined(typeof(PromptDevice), prompts) ? (PromptDevice)prompts : PromptDevice.Auto,
            };
        }

        /// <summary>保存して、今の設定（Current）を入れ替える。</summary>
        public void Save()
        {
            PlayerPrefs.SetInt(ColorVisionKey, (int)ColorVision);
            PlayerPrefs.SetInt(ShakeKey, Mathf.Clamp(Shake, 0, MaxLevel));
            PlayerPrefs.SetInt(FlashKey, Mathf.Clamp(Flash, 0, MaxLevel));
            PlayerPrefs.SetInt(HudSizeKey, Mathf.Clamp(HudSize, 0, HudSizes.Length - 1));
            PlayerPrefs.SetInt(PromptsKey, (int)Prompts);
            PlayerPrefs.SetInt(MinimapKey, Minimap ? 1 : 0);
            PlayerPrefs.Save();
            _current = Clone();
        }

        /// <summary>保存した設定を消す（初めの値に戻す。テストでも使う）。</summary>
        public static void DeleteSaved()
        {
            foreach (string key in AllKeys)
            {
                PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save();
            _current = null;
        }

        public AccessibilitySettings Clone()
        {
            return (AccessibilitySettings)MemberwiseClone();
        }

        // ドメインの再読み込みなしで再生を始めたとき（エディタの設定）に、前の再生で読んだ値を残さない。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _current = null;
        }
    }
}
