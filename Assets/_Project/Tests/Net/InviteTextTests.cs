using Airerage.Net;
using NUnit.Framework;

namespace Airerage.Net.Tests
{
    /// <summary>
    /// 友だちの招待の文（docs/23 T10-26）: 作った文から参加コードと版を読み戻せる。チャットで前後の文や引用の記号がついても、全角で
    /// 打ち直しても読める。参加コードと取り違える語（AIRERAGE・版の英数字）を拾わない。招待の文でないものは自動で入れない。
    /// </summary>
    public sealed class InviteTextTests
    {
        [Test]
        public void Compose_ThenRead_GivesBackTheCodeAndVersion_InBothLanguages()
        {
            foreach (bool japanese in new[] { true, false })
            {
                string text = InviteText.Compose("BCDF67", "HOST", "9f8c7d6b", japanese);
                Assert.That(text, Does.Contain("BCDF67"));
                Assert.That(text, Does.Contain(InviteText.GameMarker));
                Assert.That(text, Does.Contain("JOIN WITH CODE"), "入り方を書かない");
                Assert.That(text, Does.Contain("HOST"), "部屋の持ち主の名前を書かない");
                Assert.That(InviteText.TryReadInvite(text, out string code, out string version), Is.True, japanese ? "日本語" : "英語");
                Assert.That(code, Is.EqualTo("BCDF67"));
                Assert.That(version, Is.EqualTo("9f8c7d6b"));
                Assert.That(InviteText.TryExtractCode(text, out string extracted), Is.True);
                Assert.That(extracted, Is.EqualTo("BCDF67"));
            }
        }

        [Test]
        public void Compose_LeavesOutAnEmptyName_AndCleansNewlinesAndLongNames()
        {
            string empty = InviteText.Compose("BCDF67", string.Empty, "abcd1234", true);
            Assert.That(empty, Does.Not.Contain("の部屋"));
            string messy = InviteText.Compose("BCDF67", "A\nB\tC" + new string('X', 40), "abcd1234", false);
            string firstLine = messy.Split('\n')[0];
            Assert.That(firstLine, Does.Contain("ABC"), "名前の改行を取り除かない");
            Assert.That(firstLine, Does.Not.Contain(new string('X', InviteText.MaxNameLength)), "長い名前を切らない");
            Assert.That(messy.Split('\n').Length, Is.EqualTo(4), "名前の改行で行が増えた");
        }

        [Test]
        public void TryExtractCode_ReadsPlainCodes_AndCodesInsideChatMessages()
        {
            string code;
            Assert.That(InviteText.TryExtractCode(" bcdf-67 ", out code), Is.True);
            Assert.That(code, Is.EqualTo("BCDF67"), "参加コードだけの文");
            Assert.That(InviteText.TryExtractCode("> JOIN CODE: `BCDF67`\n> come quick", out code), Is.True);
            Assert.That(code, Is.EqualTo("BCDF67"), "引用の記号とコードの記号");
            Assert.That(InviteText.TryExtractCode("いまから遊ぶ？ 参加コード：ＢＣＤＦ６７ だよ", out code), Is.True);
            Assert.That(code, Is.EqualTo("BCDF67"), "全角の参加コード");
            Assert.That(InviteText.TryExtractCode("join code = ab12cd", out code), Is.True);
            Assert.That(code, Is.EqualTo("AB12CD"), "目印の後ろなら Relay の文字でなくても読む（テストの偽物のコード）");
            Assert.That(InviteText.TryExtractCode("lets play AIRERAGE, room KMNP7Q", out code), Is.True);
            Assert.That(code, Is.EqualTo("KMNP7Q"), "目印がなくても、Relay の文字だけの語が 1 つなら読む");
        }

        [Test]
        public void TryExtractCode_DoesNotGuess_WhenItIsAmbiguousOrMissing()
        {
            string code;
            Assert.That(InviteText.TryExtractCode(string.Empty, out code), Is.False);
            Assert.That(InviteText.TryExtractCode(null, out code), Is.False);
            Assert.That(InviteText.TryExtractCode("AIRERAGE で遊ぼう！", out code), Is.False, "AIRERAGE を参加コードと取り違えた");
            Assert.That(InviteText.TryExtractCode("rooms KMNP7Q or BCDF67", out code), Is.False, "候補が 2 つあるのに選んだ");
            Assert.That(InviteText.TryExtractCode("the code is coming", out code), Is.False, "「CODE」の後ろに「:」がないのに読んだ");
            Assert.That(code, Is.Empty);
        }

        [Test]
        public void TryReadInvite_OnlyAcceptsInvites_NotPlainWords()
        {
            Assert.That(InviteText.TryReadInvite("BCDF67", out _, out _), Is.False, "ただの英数字（パスワードかもしれない）を招待とみなした");
            Assert.That(InviteText.TryReadInvite("JOIN CODE: BCDF67", out _, out _), Is.False, "ゲームの目印がない");
            Assert.That(InviteText.TryReadInvite("AIRERAGE KMNP7Q", out _, out _), Is.False, "参加コードの目印がない");
            Assert.That(InviteText.TryReadInvite("AIRERAGE\nJOIN CODE: BCDF67", out string code, out string version), Is.True);
            Assert.That(code, Is.EqualTo("BCDF67"));
            Assert.That(version, Is.Empty, "版が書いていないのに版を読んだ");
        }

        [Test]
        public void NeedsExtraction_OnlyForTextThatIsNotJustACode()
        {
            Assert.That(InviteText.NeedsExtraction("BCDF67", out _), Is.False, "参加コードだけなら欄がそのまま受け取る");
            Assert.That(InviteText.NeedsExtraction("bcdf-67", out _), Is.False);
            Assert.That(InviteText.NeedsExtraction(InviteText.Compose("BCDF67", "HOST", "abcd1234", true), out string code), Is.True);
            Assert.That(code, Is.EqualTo("BCDF67"));
            Assert.That(InviteText.NeedsExtraction("hello there", out _), Is.False, "読めない文で欄を変えた");
        }

        [Test]
        public void VeryLongText_IsReadOnlyFromTheStart()
        {
            string text = InviteText.Compose("BCDF67", "HOST", "abcd1234", false) + new string('z', 100000);
            Assert.That(InviteText.TryReadInvite(text, out string code, out _), Is.True);
            Assert.That(code, Is.EqualTo("BCDF67"));
            string late = new string('z', InviteText.MaxReadLength + 10) + " JOIN CODE: BCDF67";
            Assert.That(InviteText.TryExtractCode(late, out _), Is.False, "上限より後ろまで読んだ");
        }
    }
}
