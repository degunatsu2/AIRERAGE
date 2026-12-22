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
                case "SKILLS": return Loc.T("SKILLS", "技");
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
                case "MOVE": return Loc.T("{Move} to run. Touch the glowing ring.", "{Move} で走って、光る輪に触れよう");
                case "JUMP": return Loc.T("{Jump} to jump, then {Jump} again in the air.", "{Jump} でジャンプ、空中でもう一度 {Jump}");
                case "WIRE": return Loc.T("Aim {Aim} at the anchor and hold {Wire!}.", "{Aim} でアンカーを狙って {Wire!} を押し続けよう");
                case "REEL": return Loc.T("While attached, hold {Up!} to reel up to the ring.", "つないだまま {Up!} で巻き取って、輪まで上がろう");
                case "SWING": return Loc.T("Swing, then let go of {Wire} at speed.", "振って、速いうちに {Wire} を離して飛び出そう");
                case "ATTACK": return Loc.T("{Attack} to attack. Hit the dummy 3 times.", "{Attack} で攻撃。的に 3 回当てよう");
                case "GUARD": return Loc.T("When the dummy's \"!\" turns red, press {Guard}. Block it twice.", "的の「!」が赤くなったら {Guard} でガード。2 回防ごう");
                case "SKILLS": return Loc.T("Use both skills: {Special1} and {Special2}.", "{Special1} と {Special2} で技。両方出してみよう");
                case "COINS": return Loc.T("Grab 3 coins in the air.", "空中のコインを 3 つ拾おう");
                case "BANK": return Loc.T("Touch the pillar of light (the bank).", "光の柱（拠点）に触れて、コインを確定しよう");
                default: return string.Empty;
            }
        }

        /// <summary>手順 id の理由（何のためにあるか）。</summary>
        public static string Why(string id)
        {
            switch (id)
            {
                case "MOVE": return Loc.T("The ground is just a path. The fight happens in the air.", "地上は通り道。戦いの場は空中。");
                case "JUMP": return Loc.T("One air jump until you land. Letting go of the wire gives it back.",
                    "空中ジャンプは着地まで 1 回。ワイヤーを外すと戻る。");
                case "WIRE": return Loc.T("It sticks to orange-glowing ledges and diamond anchors, and holds only while you hold the button.",
                    "オレンジに光る足場と菱形のアンカーにつながる。押している間だけつながる。");
                case "REEL": return Loc.T("No input keeps the length. Up reels in, down lets out.", "何も押さなければ長さを保つ。上で巻き取り、下で伸ばす。");
                case "SWING": return Loc.T("You keep your momentum when you let go. Release just past the bottom to fly far.",
                    "外すと勢いのまま飛ぶ。いちばん下を過ぎたあたりで離すと遠くへ。");
                case "ATTACK": return Loc.T("One ground move, four air moves by direction. Damage you deal turns into coins.",
                    "地上は地上技 1 つ、空中は方向で 4 種類。当てた威力がそのままコインになる。");
                case "GUARD": return Loc.T("A guard lasts only a moment and can't be used again right away. Right before the hit is a Just Guard.",
                    "ガードは一瞬だけで、続けては構えられない。当たる直前に押すとジャストガード。");
                case "SKILLS": return Loc.T("Every character has its own. Skills have cooldowns; R is the super, once your gauge is full.",
                    "技はキャラクターごとに違い、使うとクールタイム。R の必殺技はゲージがたまると出せる。");
                case "COINS": return Loc.T("Coins you carry can be dropped when you're hit or knocked out.",
                    "拾ったコインは「所持」。攻撃を受けたり撃破されたりすると落とす。");
                case "BANK": return Loc.T("Banked coins are your score and can't be lost. Arrive while your CHAIN lasts for a bonus.",
                    "確定したコインがスコアで、もう落とさない。CHAIN が切れる前に着くとボーナスも。");
                default: return string.Empty;
            }
        }

        /// <summary>手順 id のヒント（しばらく進まないときに出す）。</summary>
        public static string Hint(string id, InputActionAsset actions)
        {
            bool pad = InputPrompts.Active == PromptDevice.Gamepad;
            switch (id)
            {
                case "MOVE": return Loc.T("The ring is just to your right.", "輪はすぐ右にある。");
                case "JUMP": return Loc.T("Press jump again at the top of your first jump.", "1 回目のジャンプのいちばん高い所で、もう一度押す。");
                case "WIRE": return Loc.T("The wire reaches 12 m. Jump near the anchor first, then fire.", "ワイヤーが届くのは 12m まで。アンカーの近くで跳んでから撃つ。");
                case "REEL": return pad ? Loc.T("Keep the wire button held and push the left stick up.", "ワイヤーのボタンを押したまま、左スティックを上へ倒し続ける。")
                    : Loc.T("Keep the wire button held and hold W.", "ワイヤーのボタンを押したまま、W を押し続ける。");
                case "SWING": return Loc.T("Push left/right while attached to swing. You're fastest at the bottom.",
                    "つないだまま左右に押して振る。いちばん下を通るときがいちばん速い。");
                case "ATTACK": return Loc.T("Get close to the dummy first.", "まず的に近づいてから押す。");
                case "GUARD": return Loc.T("Stand next to the dummy. Pressing while the \"!\" is still yellow ends your guard before the hit.", "的のそばに立つ。「!」が黄色のうちに押すと、当たる前にガードが終わってしまう。");
                case "SKILLS": return Loc.T("Press each skill button once.", "それぞれのボタンを 1 回ずつ押す。");
                case "COINS": return Loc.T("Jump into the coins. Grab them one after another to build a CHAIN.",
                    "跳んでコインに触れる。続けて拾うと CHAIN がつながる。");
                case "BANK": return Loc.T("It's across the gap on the left. In a match, the bank moves every 40 seconds.",
                    "左の谷の向こう側にある。試合では、拠点は 40 秒ごとに移る。");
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
