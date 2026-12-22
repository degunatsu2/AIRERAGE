using System.Collections.Generic;
using System.Text;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine.InputSystem;

namespace Airerage.Runtime.Tutorial
{
    /// <summary>
    /// チュートリアル（docs/23 T10-19）の手順ごとの文。文の中の {Jump} などは、今の機器（U-8 の操作の説明の機器）の割り当ての名前のキーの絵
    /// にする（{Wire!} の「!」は押し続けるキー）。オプションの CONTROLS で割り当てを変えても、その名前を出す。
    /// - 見出し: 何を覚えるか（1 語）。
    /// - 指示: 何をすればよいか（1 行。キーの絵つき）。
    /// - 理由: 何のためにあるか（スカルガールズとストリートファイター 6 のチュートリアルのように、操作だけでなく使いどころを添える）。
    /// - ヒント: しばらく進まないときだけ出す、もう一歩くわしい説明。
    /// </summary>
    public static class TutorialTexts
    {
        /// <summary>指示の 1 つの部品（文か、キーの絵）。</summary>
        public readonly struct Token
        {
            public readonly string Text;
            public readonly bool IsKey;
            public readonly bool Hold;

            public Token(string text, bool isKey, bool hold)
            {
                Text = text;
                IsKey = isKey;
                Hold = hold;
            }
        }

        /// <summary>手順 id の見出し。</summary>
        public static string Title(string id)
        {
            switch (id)
            {
                case "MOVE": return Loc.T("MOVE", "移動");
                case "JUMP": return Loc.T("JUMP", "ジャンプ");
                case "WIRE": return Loc.T("WIRE", "ワイヤー");
                case "REEL": return Loc.T("REEL IN", "巻き取り");
                case "SWING": return Loc.T("SWING", "振り子");
                case "ATTACK": return Loc.T("ATTACK", "攻撃");
                case "GUARD": return Loc.T("GUARD", "ガード");
                case "SKILLS": return Loc.T("SKILLS", "特殊攻撃");
                case "COINS": return Loc.T("COINS", "コイン");
                case "BANK": return Loc.T("BANK", "拠点");
                default: return id;
            }
        }

        /// <summary>手順 id の指示（キーの絵つき）。</summary>
        public static List<Token> Instruction(string id, InputActionAsset actions)
        {
            return Parse(InstructionText(id), actions);
        }

        // 指示の文（{} はキーの絵）。
        private static string InstructionText(string id)
        {
            switch (id)
            {
                case "MOVE": return Loc.T("{Move} to run. Reach the glowing ring.", "{Move} で移動し、光る輪に触れる");
                case "JUMP": return Loc.T("{Jump} to jump. {Jump} again in the air.", "{Jump} でジャンプ、空中でもう一度 {Jump}");
                case "WIRE": return Loc.T("Aim {Aim} at the anchor and hold {Wire!}.", "{Aim} でアンカーを狙い、{Wire!} を長押し");
                case "REEL": return Loc.T("While attached, hold {Up!} to reel in to the ring.", "接続中に {Up!} で巻き取り、輪まで上がる");
                case "SWING": return Loc.T("Swing, then release {Wire} at speed.", "振り子で加速し、{Wire} を離して飛び出す");
                case "ATTACK": return Loc.T("{Attack} to attack. Hit the dummy 3 times.", "{Attack} で攻撃。ダミーに3回当てる");
                case "GUARD": return Loc.T("When the dummy's \"!\" turns red, press {Guard}. Block it twice.", "ダミーの「!」が赤くなったら {Guard} でガード。2回防ぐ");
                case "SKILLS": return Loc.T("Use both skills: {Special1} and {Special2}.", "{Special1} と {Special2} で特殊攻撃。両方を使う");
                case "COINS": return Loc.T("Collect 3 coins.", "空中のコインを3枚拾う");
                case "BANK": return Loc.T("Touch the bank (the pillar of light).", "拠点（光の柱）に触れ、コインを確定する");
                default: return string.Empty;
            }
        }

        /// <summary>手順 id の理由（何のためにあるか）。</summary>
        public static string Why(string id)
        {
            switch (id)
            {
                case "MOVE": return Loc.T("Most of the fight is in the air. Use the ground to build speed.", "戦闘は空中が中心。地上は助走に使う。");
                case "JUMP": return Loc.T("One air jump. Landing or releasing the wire restores it.",
                    "空中ジャンプは1回。着地するか、ワイヤーを離すと回復する。");
                case "WIRE": return Loc.T("Attaches to orange-glowing platforms and diamond anchors. Release the button to detach.",
                    "オレンジに光る足場と、菱形のアンカーに接続できる。ボタンを離すと解除。");
                case "REEL": return Loc.T("Up reels in, down lets out. With no input, the length is kept.", "上で巻き取り、下で伸ばす。入力がなければ長さを保つ。");
                case "SWING": return Loc.T("You keep your speed on release. Release just past the bottom to fly farthest.",
                    "離した瞬間の速さで飛ぶ。最下点の直後に離すと遠くまで届く。");
                case "ATTACK": return Loc.T("One ground attack, four air attacks by direction. Damage dealt becomes coins.",
                    "攻撃は地上1種類、空中4種類（方向入力で変化）。与えたダメージ分のコインを獲得する。");
                case "GUARD": return Loc.T("Guard is brief and has a cooldown. Guarding right before a hit is a Just Guard.",
                    "効果は一瞬で、連続では使えない。命中の直前に押すとジャストガード。");
                case "SKILLS": return Loc.T("Skills differ by character and have cooldowns. The super (R) uses your gauge.",
                    "効果はキャラクターごとに異なり、使用後はクールタイム。必殺技（R）はゲージを消費する。");
                case "COINS": return Loc.T("You drop held coins when hit or knocked out.",
                    "所持コインは、攻撃を受けるか撃破されると落とす。");
                case "BANK": return Loc.T("Banked coins are your score and are never dropped. Bank during a CHAIN for a bonus.",
                    "確定したコインがスコアになり、落とすこともない。CHAIN 中に触れるとボーナス。");
                default: return string.Empty;
            }
        }

        /// <summary>手順 id のヒント（しばらく進まないときに出す）。</summary>
        public static string Hint(string id, InputActionAsset actions)
        {
            bool pad = InputPrompts.Active == PromptDevice.Gamepad;
            switch (id)
            {
                case "MOVE": return Loc.T("The ring is to your right.", "輪は右側にある。");
                case "JUMP": return Loc.T("Press again at the top of the first jump.", "1回目のジャンプの頂点でもう一度押す。");
                case "WIRE": return Loc.T("Range is 12 m. Jump near the anchor, then fire.", "射程は12m。アンカーの近くでジャンプしてから撃つ。");
                case "REEL": return pad ? Loc.T("Hold the wire button and push the left stick up.", "ワイヤーのボタンを押したまま、左スティックを上に倒す。")
                    : Loc.T("Hold the wire button and W.", "ワイヤーのボタンを押したまま、W を長押しする。");
                case "SWING": return Loc.T("Swing with left/right while attached. Speed peaks at the bottom.",
                    "接続中に左右の入力で振る。速さは最下点で最大になる。");
                case "ATTACK": return Loc.T("Move next to the dummy before attacking.", "ダミーの近くで攻撃する。");
                case "GUARD": return Loc.T("Stand next to the dummy. While the \"!\" is yellow, it is too early.", "ダミーの近くに立つ。「!」が黄色のうちは早すぎる。");
                case "SKILLS": return Loc.T("Press each button once.", "それぞれのボタンを1回ずつ押す。");
                case "COINS": return Loc.T("Jump to touch them. Collecting in succession builds a CHAIN.",
                    "ジャンプで触れる。続けて拾うと CHAIN になる。");
                case "BANK": return Loc.T("It is across the gap to the left. In a match, the bank moves every 40 seconds.",
                    "左の谷の向こう側にある。試合中は40秒ごとに移動する。");
                default: return string.Empty;
            }
        }

        // 文を部品に分ける（{名前} はキーの絵。{名前!} は押し続けるキー）。
        private static List<Token> Parse(string text, InputActionAsset actions)
        {
            var tokens = new List<Token>();
            var plain = new StringBuilder();
            int i = 0;
            while (i < text.Length)
            {
                int open = text.IndexOf('{', i);
                if (open < 0)
                {
                    plain.Append(text, i, text.Length - i);
                    break;
                }
                int close = text.IndexOf('}', open + 1);
                if (close < 0)
                {
                    plain.Append(text, i, text.Length - i);
                    break;
                }
                plain.Append(text, i, open - i);
                if (plain.Length > 0)
                {
                    tokens.Add(new Token(plain.ToString(), false, false));
                    plain.Clear();
                }
                string name = text.Substring(open + 1, close - open - 1);
                bool hold = name.EndsWith("!");
                if (hold)
                {
                    name = name.Substring(0, name.Length - 1);
                }
                foreach (string key in KeysOf(name, actions))
                {
                    tokens.Add(new Token(key, true, hold));
                }
                i = close + 1;
            }
            if (plain.Length > 0)
            {
                tokens.Add(new Token(plain.ToString(), false, false));
            }
            return tokens;
        }

        /// <summary>操作 name のキーの絵の文字（今の機器の割り当て。移動などは決まった名前）。</summary>
        public static string[] KeysOf(string name, InputActionAsset actions)
        {
            bool pad = InputPrompts.Active == PromptDevice.Gamepad;
            switch (name)
            {
                case "Move": return pad ? new[] { "L STICK" } : new[] { "A", "D" };
                case "Up": return pad ? new[] { "L STICK ↑" } : new[] { "W" };
                case "Aim": return pad ? new[] { "R STICK" } : new[] { "MOUSE" };
                default:
                    return new[] { BindingSettings.KeyName(actions, name, pad ? BindingSettings.Column.Gamepad : BindingSettings.Column.Keyboard) };
            }
        }
    }
}
