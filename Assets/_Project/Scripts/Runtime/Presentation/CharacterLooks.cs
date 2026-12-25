using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>色違いで色を替える所の役（3D モデルの材質は、画素ごとにどの役かを _ZoneMap で持つ）。</summary>
    public enum ColorRole
    {
        /// <summary>服の主な色（上着）。</summary>
        Main = 0,
        /// <summary>差し色（靴・ファスナーの布）。</summary>
        Accent = 1,
        /// <summary>下の服の色（ショーツ・えり）。</summary>
        Sub = 2,
        /// <summary>白い所（シャツ・靴下・靴底）。</summary>
        Light = 3,
        /// <summary>黒い所（スパッツ）。</summary>
        Dark = 4,
        /// <summary>髪と眉とまつげ。</summary>
        Hair = 5,
        Eye = 6,
        Skin = 7,
        /// <summary>ストックホルダーのコアと線、魔法陣・ワイヤー・ガードの光。</summary>
        Core = 8,
    }

    /// <summary>
    /// 色違い 1 つの、役ごとの色（docs/23 6.28b）。3D モデルのキャラクターは、服だけでなく髪・目・肌・コアもこの色にする。
    /// 番号は CharacterPalettes と同じ。20 色で、服の主な色・差し色・髪・目・肌の組み合わせが重ならないように決める（CharacterLookTests が差を確かめる）。
    /// </summary>
    public sealed class CharacterLook
    {
        public const int Roles = 9;

        private readonly Color[] _colors;

        internal CharacterLook(params uint[] colors)
        {
            _colors = new Color[Roles];
            for (int i = 0; i < Roles; i++)
            {
                _colors[i] = new Color(((colors[i] >> 16) & 255) / 255f, ((colors[i] >> 8) & 255) / 255f, (colors[i] & 255) / 255f);
            }
        }

        public Color this[ColorRole role] => _colors[(int)role];
    }

    public static class CharacterLooks
    {
        // 肌の色。
        private const uint Fair = 0xFFDCC5, Porcelain = 0xFFECE2, Tan = 0xEBBB92, Brown = 0xBC8055, Deep = 0x86573D, AshBlue = 0xB6C4D8, AshEarth = 0xC3C1A6;

        /// <summary>番号順の 20 色（役の順は ColorRole: 主な色・差し色・下の服・白・黒・髪・目・肌・コア）。0 番は STORM RUNNER の元の色。</summary>
        public static readonly CharacterLook[] All =
        {
            new CharacterLook(0x14D8C6, 0xBDEB12, 0x22305A, 0xF7F8FC, 0x16181E, 0x4A3A36, 0x3BD0CD, Fair, 0x14D8C6),        // DEFAULT
            new CharacterLook(0xF0502E, 0x8547F0, 0xE9DDC8, 0x34343E, 0x4A4A56, 0xEDE8EA, 0xF04A32, Tan, 0xFF5C3A),          // RIVAL
            new CharacterLook(0x24408F, 0x79B0FF, 0x141626, 0xBAC5E0, 0x0F111C, 0x20284E, 0x9CC0FF, Porcelain, 0x5C9CFF),    // MIDNIGHT
            new CharacterLook(0xFFA6C4, 0xFFF0A8, 0x7A3350, 0xFFF6F8, 0x432638, 0xF28CB2, 0x68BE5C, Fair, 0xFF7FB2),         // SAKURA
            new CharacterLook(0x1F9C69, 0xE8C860, 0x143E30, 0xF2F0E0, 0x12261F, 0x24443A, 0x45DC94, Tan, 0x43E6A0),          // JADE
            new CharacterLook(0xD2201C, 0xFFB428, 0x2E1012, 0x4A4044, 0x170B0E, 0xFF6E22, 0xFFC622, Brown, 0xFF6A20),        // INFERNO
            new CharacterLook(0xFFE040, 0xFF62A6, 0x3E72E2, 0xFFFFFF, 0x2A3656, 0xF7DC82, 0x3E90F2, Fair, 0xFFD62E),         // LEMON POP
            new CharacterLook(0xF1F1F4, 0x18181E, 0x303037, 0xC6C6CE, 0x0D0D12, 0x15151B, 0x9A9AA6, Porcelain, 0xE8EEFF),    // MONOCHROME
            new CharacterLook(0x6D24D4, 0xFF45DA, 0x1C113C, 0xE6DCFF, 0x130B26, 0xB994F2, 0xFF58DC, Deep, 0xB565FF),         // ULTRAVIOLET
            new CharacterLook(0xFF7D1E, 0x2754DC, 0xF4F0E8, 0xFFF6EA, 0x2C3556, 0x6A3420, 0x3486EA, Tan, 0xFF9C34),          // TANGERINE
            new CharacterLook(0x2A4BCE, 0xF5C746, 0xEFEFF5, 0xFFFFFF, 0x1E2654, 0xF5DD9A, 0x3362E4, Porcelain, 0xFFD354),    // ROYAL
            new CharacterLook(0x434756, 0xE2243F, 0x181920, 0x9FA7B7, 0x0D0D13, 0xF2F4F8, 0xEA2840, AshBlue, 0xFF3350),      // PHANTOM
            new CharacterLook(0xA9F0D5, 0x5E3826, 0x4E2F20, 0xFFF5E6, 0x301D16, 0x90E2C7, 0x92592F, Fair, 0x84F2D0),         // MINT CHOCO
            new CharacterLook(0xD6EBFA, 0x54ACEA, 0x5F82AB, 0xFFFFFF, 0x284462, 0xACD6F3, 0x46A4F2, Porcelain, 0x90DCFF),    // GLACIER
            new CharacterLook(0xC4582E, 0xF1DBAC, 0x41697A, 0xF0E6D0, 0x2C231C, 0x35221A, 0xCC8E30, Deep, 0xFFC670),         // DESERT
            new CharacterLook(0x1B1C25, 0xFF36AC, 0x282A35, 0x44ECFF, 0x0B0B11, 0x30DCF6, 0xFF4CB8, Fair, 0xFF44B8),         // NEON CITY
            new CharacterLook(0x7E1A38, 0xCDA3AB, 0x2D1623, 0xF0E4E0, 0x1B0D15, 0x6A142D, 0xB651E4, Porcelain, 0xFF5280),    // WINE
            new CharacterLook(0x707639, 0xFF8E24, 0x3E4029, 0xDAD6BA, 0x1E1F15, 0xBC5630, 0x74AE3E, Brown, 0xC2EA52),        // RANGER
            new CharacterLook(0xE8CB8E, 0xFFFAF0, 0x211D24, 0xFFF8EA, 0x151318, 0xDCD5CF, 0xDBAC3C, Deep, 0xFFE290),         // CHAMPAGNE
            new CharacterLook(0x617060, 0xA460D4, 0x2F2D3A, 0xBCC2AC, 0x18171D, 0x84A65E, 0xDAF25E, AshEarth, 0x9EFF60),     // GRAVEYARD
        };

        public static CharacterLook Of(int palette)
        {
            return All[CharacterPalettes.Clamp(palette)];
        }

        /// <summary>
        /// 影の面の色: 暗くして、色相を青紫の側へ少し寄せる（アニメの影の付け方。黒を混ぜると濁る）。黄色だけは、近い側の橙へ寄せる。
        /// 肌は赤みを足す（土気色の肌は青みのまま）。白は青みのある灰色にする。
        /// </summary>
        public static Color ShadeOf(Color color, ColorRole role)
        {
            Vector3 lab = OkLab.From(color);
            float chroma = Mathf.Sqrt(lab.y * lab.y + lab.z * lab.z);
            float hue = Mathf.Atan2(lab.z, lab.y) * Mathf.Rad2Deg;
            if (role == ColorRole.Skin)
            {
                bool warm = lab.y > 0f;
                float turned = warm ? Mathf.LerpAngle(hue, 32f, 0.55f) : hue;
                return OkLab.ToColor(Polar(lab.x * 0.86f, chroma * (warm ? 1.45f : 1.25f), turned));
            }
            if (chroma < 0.03f)
            {
                // 白・黒・灰色: うっすら青くする。
                return OkLab.ToColor(new Vector3(lab.x * 0.86f, lab.y * 0.5f, lab.z * 0.5f - 0.03f * lab.x));
            }
            float cool = hue > 70f && hue < 120f ? Mathf.MoveTowardsAngle(hue, 60f, 22f) : Mathf.MoveTowardsAngle(hue, 285f, 16f);
            return OkLab.ToColor(Polar(lab.x * 0.76f, chroma * 0.9f, cool));
        }

        /// <summary>まつげと眉の色: 髪と同じ色。明るい髪では、目の形がぼやけないように、同じ色相のまま少し濃くする。</summary>
        public static Color LashOf(Color hair)
        {
            Vector3 lab = OkLab.From(hair);
            float deep = Mathf.InverseLerp(0.45f, 0.85f, lab.x);
            lab.x *= Mathf.Lerp(1f, 0.76f, deep);
            lab.y *= Mathf.Lerp(1f, 1.15f, deep);
            lab.z *= Mathf.Lerp(1f, 1.15f, deep);
            return OkLab.ToColor(lab);
        }

        /// <summary>
        /// 目の絵の中の色相の差（上は紺、下は若草）の残し方。青や緑の目はそのまま上を紫の側へ。赤から黄緑までの暖かい色の目は、反対へ
        /// 回して、上を赤い側・下を黄色い側にする（そのままだと、黄色い目の上が緑になる）。
        /// </summary>
        public static float EyeTurn(Color eye)
        {
            Vector3 lab = OkLab.From(eye);
            float hue = Mathf.Repeat(Mathf.Atan2(lab.z, lab.y) * Mathf.Rad2Deg, 360f);
            return hue < 125f || hue > 350f ? -0.45f : 0.7f;
        }

        private static Vector3 Polar(float lightness, float chroma, float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector3(lightness, chroma * Mathf.Cos(angle), chroma * Mathf.Sin(angle));
        }
    }

    /// <summary>見た目の明るさと色みで色を扱う OKLab。シェーダー（CharacterToon の ToLab・FromLab）と同じ式。</summary>
    public static class OkLab
    {
        public static Vector3 From(Color color)
        {
            Color c = color.linear;
            float l = Root(0.4122214708f * c.r + 0.5363325363f * c.g + 0.0514459929f * c.b);
            float m = Root(0.2119034982f * c.r + 0.6806995451f * c.g + 0.1073969566f * c.b);
            float s = Root(0.0883024619f * c.r + 0.2817188376f * c.g + 0.6299787005f * c.b);
            return new Vector3(0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s, 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s,
                0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
        }

        public static Color ToColor(Vector3 lab)
        {
            float l = Cube(lab.x + 0.3963377774f * lab.y + 0.2158037573f * lab.z);
            float m = Cube(lab.x - 0.1055613458f * lab.y - 0.0638541728f * lab.z);
            float s = Cube(lab.x - 0.0894841775f * lab.y - 1.2914855480f * lab.z);
            var linear = new Color(Mathf.Clamp01(4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s),
                Mathf.Clamp01(-1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s), Mathf.Clamp01(-0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s));
            Color result = linear.gamma;
            result.a = 1f;
            return result;
        }

        private static float Root(float x) => Mathf.Pow(Mathf.Max(x, 0f), 1f / 3f);

        private static float Cube(float x) => x * x * x;
    }
}
