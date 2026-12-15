using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 色覚の補正（A-5。docs/23 T10-4）: オプションの COLOR VISION に合わせて、人（1P〜8P）とチーム（RED・BLUE・GREEN・YELLOW）の色と、
    /// キルログの「撃破した人・された人」の色を、見分けやすい色の組に入れ替える。画面全体に色のフィルターをかけるのではなく（IGDA の
    /// アクセシビリティの分科会の勧め: フィルターは色覚に障害のない人の見え方を悪くするだけで、見分けにくい色の組は直らない）、
    /// 意味のある色だけを入れ替える。色だけで伝えない（人の番号・名前、チームの名前、キルログの絵）は今までどおり。
    /// 色の組は、Machado ほか（2009）の色覚の模擬で 1 型・2 型（RED-GREEN）、3 型（BLUE-YELLOW）の見え方にしたときの CIEDE2000 の色差が
    /// いちばん小さい組でも大きくなるように選んだ（docs/23 6.4。今の色の 1 型の見え方では、8 人の色のうち 2 つがほぼ同じ色に見えていた）。
    /// チームの色は名前（RED など）から離れすぎない色の範囲で選んだ。補正しない（OFF）ときは、渡された元の色をそのまま返す。
    /// </summary>
    public static class ColorVisionPalette
    {
        // 1P〜8P（RED-GREEN）。色差の最小: 1 型 16.8、2 型 17.2（今の色は 0.1 と 3.7）。
        private static readonly Color[] RedGreenPlayers =
        {
            new Color(1f, 0.1f, 0.1f),
            new Color(0.07f, 0.49f, 0.7f),
            new Color(0.39f, 0.7f, 0.64f),
            new Color(0.7f, 0.39f, 0.39f),
            new Color(0.4f, 1f, 0.96f),
            new Color(1f, 0.75f, 0.25f),
            new Color(0.09f, 0.74f, 0.9f),
            new Color(0.55f, 1f, 0.73f),
        };

        // 1P〜8P（BLUE-YELLOW）。色差の最小: 3 型 20.3（今の色は 8.5）。
        private static readonly Color[] BlueYellowPlayers =
        {
            new Color(1f, 0f, 0f),
            new Color(0.1f, 0.4f, 1f),
            new Color(0.23f, 0.7f, 0f),
            new Color(0.73f, 0f, 1f),
            new Color(0.4f, 1f, 0.96f),
            new Color(1f, 0.55f, 0.55f),
            new Color(0.67f, 0.55f, 1f),
            new Color(1f, 0.88f, 0.55f),
        };

        // チーム 1〜4（RED・BLUE・GREEN・YELLOW）。RED-GREEN の色差の最小: 1 型 25.2、2 型 28.5（今の色は 5.9 と 11.3）。
        private static readonly Color[] RedGreenTeams =
        {
            new Color(0.85f, 0.2f, 0.35f),
            new Color(0.25f, 0.5f, 1f),
            new Color(0.3f, 0.9f, 0.8f),
            new Color(0.95f, 0.8f, 0.1f),
        };

        // BLUE-YELLOW の色差の最小: 3 型 35.0（今の色は 19.7）。
        private static readonly Color[] BlueYellowTeams =
        {
            new Color(0.95f, 0.2f, 0.2f),
            new Color(0.55f, 0.35f, 0.9f),
            new Color(0.2f, 0.85f, 0.45f),
            new Color(1f, 0.9f, 0.3f),
        };

        // キルログ（RED-GREEN）: 撃破した人は空色、された人は橙（緑と赤の代わり。2 型の色差 15.9 → 58.0）。
        private static readonly Color RedGreenPositive = new Color(0.35f, 0.7f, 1f);
        private static readonly Color RedGreenNegative = new Color(1f, 0.6f, 0.15f);

        /// <summary>今の補正。</summary>
        public static ColorVisionMode Mode => AccessibilitySettings.Current.ColorVision;

        /// <summary>人 index（0 が 1P）の色。補正しないときと 9 人目以降は normal。</summary>
        public static Color Player(int index, Color normal)
        {
            return Pick(Mode, RedGreenPlayers, BlueYellowPlayers, index, normal);
        }

        /// <summary>チーム team（1〜4）の色。補正しないときとチームなしは normal。</summary>
        public static Color Team(int team, Color normal)
        {
            return Pick(Mode, RedGreenTeams, BlueYellowTeams, team - 1, normal);
        }

        /// <summary>良い側（キルログの撃破した人）の色。</summary>
        public static Color Positive(Color normal)
        {
            return Mode == ColorVisionMode.RedGreen ? RedGreenPositive : normal;
        }

        /// <summary>悪い側（キルログの撃破された人）の色。</summary>
        public static Color Negative(Color normal)
        {
            return Mode == ColorVisionMode.RedGreen ? RedGreenNegative : normal;
        }

        /// <summary>mode のときの人 index の色（テスト用。補正しないときは null）。</summary>
        public static Color? PlayerFor(ColorVisionMode mode, int index)
        {
            Color picked = Pick(mode, RedGreenPlayers, BlueYellowPlayers, index, Color.clear);
            return picked == Color.clear ? (Color?)null : picked;
        }

        /// <summary>mode のときのチーム team の色（テスト用。補正しないときは null）。</summary>
        public static Color? TeamFor(ColorVisionMode mode, int team)
        {
            Color picked = Pick(mode, RedGreenTeams, BlueYellowTeams, team - 1, Color.clear);
            return picked == Color.clear ? (Color?)null : picked;
        }

        private static Color Pick(ColorVisionMode mode, Color[] redGreen, Color[] blueYellow, int index, Color normal)
        {
            Color[] palette = mode == ColorVisionMode.RedGreen ? redGreen : mode == ColorVisionMode.BlueYellow ? blueYellow : null;
            return palette != null && index >= 0 && index < palette.Length ? palette[index] : normal;
        }
    }
}
