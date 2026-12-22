using System.Collections.Generic;
using System.Text;

namespace Airerage.Net
{
    /// <summary>
    /// 友だちの招待の文（docs/23 T10-26。O-6【仮】。D-104 は未決定）。待機所の COPY INVITE が、参加コード・入り方・版を書いた短い文を作り、
    /// 受け取った人は参加コードの欄にこの文をまるごと貼っても入れる（文から参加コードを取り出す）。パッケージは足さない。
    /// Relay の参加コードは大文字・小文字を区別しない 6〜12 文字で、母音と 0〜5 を含まない 20 種類の文字だけでできている
    /// （Unity の JoinRequest の説明）。取り出すときは、まず「JOIN CODE:」「参加コード:」の後ろを読み、なければその文字だけでできた
    /// 語が 1 つだけあるときにそれを使う（「AIRERAGE」は母音を含むので参加コードと取り違えない）。
    /// </summary>
    public static class InviteText
    {
        /// <summary>招待の文の目印（貼られた文が招待かを見分ける。大文字・小文字は問わない）。</summary>
        public const string GameMarker = "AIRERAGE";

        /// <summary>Relay の参加コードに使われる文字（Unity の JoinRequest の説明）。</summary>
        public const string RelayAlphabet = "6789BCDFGHJKLMNPQRTW";

        /// <summary>読む文の長さの上限（クリップボードにとても長い文があっても、先頭だけを読む）。</summary>
        public const int MaxReadLength = 4000;

        /// <summary>招待の文に書く名前の長さの上限。</summary>
        public const int MaxNameLength = 16;

        // 参加コードの前に書く言葉（長いものから調べる。「CODE」は英語の文の「JOIN CODE」の一部でもある）。
        private static readonly string[] CodeMarkers = { "JOIN CODE", "参加コード", "CODE", "コード" };
        private static readonly string[] VersionMarkers = { "VERSION", "バージョン", "版", "VER" };

        /// <summary>招待の文（japanese なら日本語）。hostName は部屋の持ち主の名前（空なら書かない）、version は版の短い形。</summary>
        public static string Compose(string code, string hostName, string version, bool japanese)
        {
            string name = CleanName(hostName);
            var builder = new StringBuilder(200);
            if (japanese)
            {
                builder.Append(GameMarker).Append(" の対戦ルームに招待されています");
                if (name.Length > 0)
                {
                    builder.Append("（").Append(name).Append(" のルーム）");
                }
                builder.Append('\n').Append("参加コード: ").Append(code);
                builder.Append('\n').Append("参加方法: NETWORK → ONLINE MATCH → JOIN WITH CODE（この文を貼り付けても入力できます）");
                if (!string.IsNullOrEmpty(version))
                {
                    builder.Append('\n').Append("バージョン: ").Append(version);
                }
            }
            else
            {
                builder.Append("Invitation to an ").Append(GameMarker).Append(" room");
                if (name.Length > 0)
                {
                    builder.Append(" (").Append(name).Append("'s room)");
                }
                builder.Append('\n').Append("JOIN CODE: ").Append(code);
                builder.Append('\n').Append("How to join: NETWORK > ONLINE MATCH > JOIN WITH CODE (you can paste this whole message)");
                if (!string.IsNullOrEmpty(version))
                {
                    builder.Append('\n').Append("Version: ").Append(version);
                }
            }
            return builder.ToString();
        }

        /// <summary>
        /// 文から参加コードを取り出す（参加コードだけの文・招待の文・チャットの引用の記号や前後の文がついた文）。読めなければ false。
        /// </summary>
        public static bool TryExtractCode(string text, out string code)
        {
            code = string.Empty;
            string source = Prepare(text);
            if (source.Length == 0)
            {
                return false;
            }
            // 1. 参加コードだけ（空白・ハイフンつきでもよい）。
            string plain = JoinCodes.Normalize(source.Trim());
            if (plain.Length > 0)
            {
                code = plain;
                return true;
            }
            // 2. 「JOIN CODE:」「参加コード:」の後ろ。
            string upper = source.ToUpperInvariant();
            foreach (string marker in CodeMarkers)
            {
                int at = upper.IndexOf(marker, System.StringComparison.Ordinal);
                while (at >= 0)
                {
                    if (TryReadAfter(source, at + marker.Length, true, out string found))
                    {
                        string normalized = JoinCodes.Normalize(found);
                        if (normalized.Length > 0)
                        {
                            code = normalized;
                            return true;
                        }
                    }
                    at = upper.IndexOf(marker, at + marker.Length, System.StringComparison.Ordinal);
                }
            }
            // 3. Relay の参加コードの文字だけでできた語が 1 つだけ。
            var candidates = new List<string>();
            foreach (string word in Words(upper))
            {
                if (word.Length >= 6 && word.Length <= JoinCodes.MaxLength && IsRelayWord(word) && !candidates.Contains(word))
                {
                    candidates.Add(word);
                }
            }
            if (candidates.Count == 1)
            {
                code = candidates[0];
                return true;
            }
            return false;
        }

        /// <summary>
        /// 招待の文か（目印「AIRERAGE」と、参加コードの前の言葉がある）。そうなら参加コードと、書いてあれば版（なければ空）を返す。
        /// クリップボードから自動で入れるのはこれだけ（ただの英数字の語は、パスワードなどかもしれないので入れない）。
        /// </summary>
        public static bool TryReadInvite(string text, out string code, out string version)
        {
            code = string.Empty;
            version = string.Empty;
            string source = Prepare(text);
            string upper = source.ToUpperInvariant();
            if (upper.IndexOf(GameMarker, System.StringComparison.Ordinal) < 0 || !HasCodeMarker(upper))
            {
                return false;
            }
            if (!TryExtractCode(source, out code))
            {
                return false;
            }
            foreach (string marker in VersionMarkers)
            {
                int at = upper.IndexOf(marker, System.StringComparison.Ordinal);
                if (at >= 0 && TryReadAfter(source, at + marker.Length, true, out string found) && found.Length > 0)
                {
                    version = found.Length > 16 ? found.Substring(0, 16) : found;
                    break;
                }
            }
            return true;
        }

        /// <summary>
        /// 参加コードの欄に貼られた文を、欄に入れる参加コードに直す必要があるか（招待の文など、参加コードだけではない文から取り出せた）。
        /// 参加コードだけの文なら、欄がいつもどおりに受け取るので false。
        /// </summary>
        public static bool NeedsExtraction(string pasted, out string code)
        {
            code = string.Empty;
            string source = Prepare(pasted);
            if (source.Length == 0 || JoinCodes.Normalize(source.Trim()).Length > 0)
            {
                return false;
            }
            return TryExtractCode(source, out code);
        }

        // 読む前に、長さを切り、全角の英数字と記号を半角に、全角の空白を半角にする。
        private static string Prepare(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            string clipped = text.Length > MaxReadLength ? text.Substring(0, MaxReadLength) : text;
            var builder = new StringBuilder(clipped.Length);
            foreach (char c in clipped)
            {
                if (c >= '\uFF01' && c <= '\uFF5E' && c != '\uFF1A')
                {
                    builder.Append((char)(c - 0xFEE0));
                }
                else if (c == '\u3000')
                {
                    builder.Append(' ');
                }
                else
                {
                    builder.Append(c);
                }
            }
            return builder.ToString();
        }

        // at から、区切り（「:」「：」・空白・かっこ・引用の記号）を飛ばして、英数字とハイフンの続きを読む。区切りの「:」がなければ
        // needColon のとき読まない（「CODE」が別の語の一部だったとき）。
        private static bool TryReadAfter(string source, int at, bool needColon, out string found)
        {
            found = string.Empty;
            int i = at;
            bool colon = false;
            while (i < source.Length)
            {
                char c = source[i];
                if (c == ':' || c == '：' || c == '=')
                {
                    colon = true;
                    i++;
                }
                else if (c == ' ' || c == '\t' || c == '「' || c == '[' || c == '(' || c == '`' || c == '*' || c == '"' || c == '\'')
                {
                    i++;
                }
                else
                {
                    break;
                }
            }
            if (needColon && !colon)
            {
                return false;
            }
            int start = i;
            while (i < source.Length && (IsAsciiLetterOrDigit(source[i]) || (source[i] == '-' && i > start)))
            {
                i++;
            }
            found = source.Substring(start, i - start).TrimEnd('-');
            return found.Length > 0;
        }

        private static bool HasCodeMarker(string upper)
        {
            foreach (string marker in CodeMarkers)
            {
                if (upper.IndexOf(marker, System.StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        // 英数字の続き（それ以外の文字で区切った語）。
        private static IEnumerable<string> Words(string upper)
        {
            int start = -1;
            for (int i = 0; i <= upper.Length; i++)
            {
                bool inside = i < upper.Length && IsAsciiLetterOrDigit(upper[i]);
                if (inside && start < 0)
                {
                    start = i;
                }
                else if (!inside && start >= 0)
                {
                    yield return upper.Substring(start, i - start);
                    start = -1;
                }
            }
        }

        private static bool IsRelayWord(string word)
        {
            foreach (char c in word)
            {
                if (RelayAlphabet.IndexOf(c) < 0)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsAsciiLetterOrDigit(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
        }

        // 招待の文に書く名前（改行などを除き、長さを切る）。
        private static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }
            var builder = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (!char.IsControl(c))
                {
                    builder.Append(c);
                }
            }
            string cleaned = builder.ToString().Trim();
            return cleaned.Length > MaxNameLength ? cleaned.Substring(0, MaxNameLength) : cleaned;
        }
    }
}
