using System.Text;

namespace Charu4.Core.Plugins.Macro;

/// <summary>convText の HTML 関連変換 (旧 PsTxCvtL の動作を再現)。</summary>
internal static class HtmlTextConverter
{
    private const string HtmlHead = "<html>\n<meta http-equiv=\"Content-Type\" content=\"text/html\"; charset=SHIFT_JIS>\n";
    private const string BodyHead = "<head>\n<title>\n</title>\n</head>\n<body>\n";
    private const string BodyFoot = "</body>\n</html>\n";
    private const string TableHead = "<table align=\"center\">\n";
    private const string TableFoot = "</td>\n</tr>\n</table>\n";

    /// <summary>エスケープ対象: 1=&lt; 2=&gt; 4=&amp; 8=&quot; 16=空白(&amp;nbsp;)。</summary>
    public static string Escape(string s, int flags)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (c == '<' && (flags & 1) != 0)
            {
                sb.Append("&lt;");
            }
            else if (c == '>' && (flags & 2) != 0)
            {
                sb.Append("&gt;");
            }
            else if (c == '&' && (flags & 4) != 0)
            {
                sb.Append("&amp;");
            }
            else if (c == '"' && (flags & 8) != 0)
            {
                sb.Append("&quot;");
            }
            else if (c == ' ' && (flags & 16) != 0)
            {
                sb.Append("&nbsp;");
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private static bool IsIdent(char c) => c == '_' || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

    private static bool At(string s, int i, string word) => string.CompareOrdinal(s, i, word, 0, word.Length) == 0;

    /// <summary>タグ名・属性名の大文字/小文字変換 (属性値・コメントはそのまま)。</summary>
    public static string TagCase(string s, bool upper)
    {
        var sb = new StringBuilder(s.Length);
        var mode = 0; // 0=タグ外 1=タグ内 2=コメント
        var attr = 0;
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (At(s, i, "<!-"))
            {
                mode = 2;
                sb.Append("<!-");
                i += 3;
                continue;
            }
            if (mode == 2)
            {
                if (At(s, i, "-->"))
                {
                    mode = 0;
                    sb.Append("-->");
                    i += 3;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
                continue;
            }
            if (mode == 0 && c != '<')
            {
                sb.Append(c);
                i++;
                continue;
            }

            mode = 1;
            while (i < s.Length && s[i] != '>')
            {
                var ch = s[i];
                var convert = false;
                switch (attr)
                {
                    case 0:
                        if (IsIdent(ch))
                        {
                            attr = 1;
                            convert = true;
                        }
                        break;
                    case 1:
                        if (ch == '=')
                        {
                            attr = 3;
                        }
                        else if (ch == ' ' || ch == '\t')
                        {
                            attr = 2;
                        }
                        else
                        {
                            convert = true;
                        }
                        break;
                    case 2:
                        if (ch == '=')
                        {
                            attr = 3;
                        }
                        else if (IsIdent(ch))
                        {
                            attr = 1;
                            convert = true;
                        }
                        break;
                    case 3:
                        if (ch == '"')
                        {
                            attr = 5;
                        }
                        else if (ch == '\'')
                        {
                            attr = 6;
                        }
                        else if (ch != ' ' && ch != '\t')
                        {
                            attr = 4;
                        }
                        break;
                    case 4:
                        if (ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r')
                        {
                            attr = 0;
                        }
                        break;
                    case 5:
                        if (ch == '"')
                        {
                            attr = 0;
                        }
                        break;
                    case 6:
                        if (ch == '\'')
                        {
                            attr = 0;
                        }
                        break;
                }
                sb.Append(convert && ch < 0x80 ? (upper ? char.ToUpperInvariant(ch) : char.ToLowerInvariant(ch)) : ch);
                i++;
            }
            if (i < s.Length)
            {
                mode = 0;
                attr = 0;
                sb.Append('>');
                i++;
            }
        }
        return sb.ToString();
    }

    /// <summary>タグの直後の単語 (先頭の空白は飛ばし、空白か delimiters の文字で終わる) を取り出す。</summary>
    private static string WordAfter(string s, int start, string delimiters, out int end)
    {
        var sb = new StringBuilder();
        var started = false;
        var i = start;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (delimiters.IndexOf(c) >= 0)
            {
                break;
            }
            var ws = c == ' ' || c == '\t' || c == '\n';
            if (!started)
            {
                if (ws)
                {
                    continue;
                }
            }
            else if (ws)
            {
                break;
            }
            sb.Append(c);
            started = true;
        }
        end = i;
        return sb.ToString();
    }

    /// <summary>HTML → テキスト (タグ・コメント除去、実体参照 5 種を戻す、空行は削除)。br=true なら &lt;br&gt; を改行にする。</summary>
    public static string HtmlToText(string s, bool br)
    {
        var result = new StringBuilder();
        var mode = 0;
        foreach (var line in MacroPluginUtil.SplitLinesKeepLf(s))
        {
            var sb = new StringBuilder();
            var i = 0;
            while (i < line.Length)
            {
                var c = line[i];
                if (At(line, i, "<!-"))
                {
                    mode = 2;
                }
                if (mode == 2)
                {
                    if (At(line, i, "-->"))
                    {
                        mode = 0;
                        i += 3;
                    }
                    else
                    {
                        i++;
                    }
                    continue;
                }
                if (mode == 0 && c == '<')
                {
                    if (br && string.Equals(WordAfter(line, i + 1, ">", out _), "br", StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append("\r\n");
                    }
                    mode = 1;
                    i++;
                    continue;
                }
                if (mode == 1)
                {
                    if (c == '>')
                    {
                        mode = 0;
                    }
                    i++;
                    continue;
                }

                if (At(line, i, "&lt;"))
                {
                    sb.Append('<');
                    i += 4;
                }
                else if (At(line, i, "&gt;"))
                {
                    sb.Append('>');
                    i += 4;
                }
                else if (At(line, i, "&nbsp;"))
                {
                    sb.Append(' ');
                    i += 6;
                }
                else if (At(line, i, "&amp;"))
                {
                    sb.Append('&');
                    i += 5;
                }
                else if (At(line, i, "&quot;"))
                {
                    sb.Append('"');
                    i += 6;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }

            var outLine = sb.ToString();
            if (outLine.Length > 0 && outLine != "\r" && outLine != "\r\n" && outLine != "\n")
            {
                result.Append(outLine);
            }
        }
        return result.ToString();
    }

    /// <summary>テキストモード入出力の再現 (入力 CRLF→LF、出力 LF→CRLF)。</summary>
    private static string TextMode(string s, Func<string, string> body)
    {
        return body(s.Replace("\r\n", "\n", StringComparison.Ordinal)).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    /// <summary>テキスト → HTML (&lt;pre&gt;)。</summary>
    public static string TextToHtmlPre(string s)
    {
        return TextMode(s, t =>
        {
            var sb = new StringBuilder(HtmlHead).Append(BodyHead).Append("<pre>\n");
            foreach (var line in MacroPluginUtil.SplitLinesKeepLf(t))
            {
                sb.Append(Escape(line, 7));
            }
            return sb.Append("</pre>\n").Append(BodyFoot).ToString();
        });
    }

    /// <summary>テキスト → HTML (表の中に &lt;br&gt; 付きで出力、タブは &amp;nbsp; に展開)。</summary>
    public static string TextToHtmlTable(string s)
    {
        return TextMode(s, t =>
        {
            var sb = new StringBuilder(HtmlHead).Append(BodyHead).Append(TableHead).Append("<tr><td>");
            foreach (var line in MacroPluginUtil.SplitLinesKeepLf(t))
            {
                var escaped = Escape(line, 7);
                var col = 0;
                foreach (var c in escaped)
                {
                    if (c == '\t')
                    {
                        var n = 4 - col % 4;
                        for (var k = 0; k < n; k++)
                        {
                            sb.Append("&nbsp;");
                        }
                        col += n;
                    }
                    else
                    {
                        sb.Append(c);
                        col += MacroPluginUtil.AnsiWidth(c);
                    }
                }
                sb.Append("<br>");
            }
            return sb.Append(TableFoot).Append(BodyFoot).ToString();
        });
    }

    /// <summary>CSV / TSV → HTML の表。</summary>
    public static string SeparatedToHtmlTable(string s, char separator)
    {
        return TextMode(s, t =>
        {
            var sb = new StringBuilder(HtmlHead).Append(BodyHead).Append(TableHead);
            foreach (var line in MacroPluginUtil.SplitLinesKeepLf(t))
            {
                sb.Append("<tr><td>");
                foreach (var c in line)
                {
                    if (c == separator)
                    {
                        sb.Append("<td>");
                    }
                    else if (c == '\n')
                    {
                        sb.Append("</tr>\n");
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
            }
            return sb.Append(TableFoot).Append(BodyFoot).ToString();
        });
    }

    /// <summary>HTML の表 → CSV / TSV (表ごとに空行で区切る)。</summary>
    public static string HtmlTableToSeparated(string s, string separator)
    {
        // 旧版は読み込み時にタブを空白にし、制御文字 (改行含む) を捨てる
        var flat = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (c == '\t')
            {
                flat.Append(' ');
            }
            else if (c >= ' ')
            {
                flat.Append(c);
            }
        }

        var text = flat.ToString();
        var sb = new StringBuilder();
        var tableCount = 0;
        var depth = 0;
        int row = -1, col = -1, outRow = 0, outCol = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (At(text, i, "<!--"))
            {
                var end = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = end < 0 ? text.Length : end + 3;
                continue;
            }
            if (text[i] == '<')
            {
                var close = text.IndexOf('>', i + 1);
                var tag = close < 0 ? text[(i + 1)..] : text[(i + 1)..close];
                i = close < 0 ? text.Length : close + 1;
                var name = WordAfter(tag, 0, "> ", out _).ToLowerInvariant();
                switch (name)
                {
                    case "table":
                        depth++;
                        if (depth == 1)
                        {
                            if (tableCount > 0)
                            {
                                sb.Append('\n');
                            }
                            tableCount++;
                            row = -1;
                            col = -1;
                            outRow = 0;
                            outCol = 0;
                        }
                        break;
                    case "/table":
                        if (depth == 1)
                        {
                            sb.Append('\n');
                        }
                        depth = Math.Max(0, depth - 1);
                        break;
                    case "tr":
                        if (depth == 1)
                        {
                            row++;
                            col = -1;
                        }
                        break;
                    case "td":
                    case "th":
                        if (depth == 1)
                        {
                            if (row < 0)
                            {
                                row = 0;
                            }
                            col++;
                        }
                        break;
                }
                continue;
            }

            var next = text.IndexOf('<', i);
            var node = next < 0 ? text[i..] : text[i..next];
            i = next < 0 ? text.Length : next;
            if (depth == 1 && row >= 0 && col >= 0 && node.Trim().Length > 0)
            {
                while (outRow < row)
                {
                    sb.Append('\n');
                    outRow++;
                    outCol = 0;
                }
                while (outCol < col)
                {
                    sb.Append(separator);
                    outCol++;
                }
                sb.Append(node);
            }
        }
        return sb.ToString().Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    /// <summary>HTML コメント (&lt;!- から --&gt; まで) を削除する。</summary>
    public static string RemoveComments(string s)
    {
        var sb = new StringBuilder(s.Length);
        var inComment = false;
        var i = 0;
        while (i < s.Length)
        {
            if (!inComment && At(s, i, "<!-"))
            {
                inComment = true;
                i += 3;
            }
            else if (inComment && At(s, i, "-->"))
            {
                inComment = false;
                i += 3;
            }
            else
            {
                if (!inComment)
                {
                    sb.Append(s[i]);
                }
                i++;
            }
        }
        return sb.ToString();
    }

    /// <summary>
    /// Word などが出力する HTML の整理: コメント (&lt;!-- --&gt;, &lt;![ ]&gt;)、style 属性、
    /// span 要素 (中身ごと)、ruby タグを削除する。
    /// </summary>
    public static string CleanTags(string s)
    {
        var sb = new StringBuilder(s.Length);
        var mode = 0; // 0=タグ外 1=タグ内 2=コメント
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (At(s, i, "<!-") || At(s, i, "<!["))
            {
                mode = 2;
                i += 3;
                continue;
            }
            if (mode == 2)
            {
                if (At(s, i, "-->"))
                {
                    mode = 0;
                    i += 3;
                }
                else if (At(s, i, "]>"))
                {
                    mode = 0;
                    i += 2;
                }
                else
                {
                    i++;
                }
                continue;
            }

            if (mode == 0 && c == '<')
            {
                var name = WordAfter(s, i + 1, ">\r\n", out var nameEnd);
                if (name.Equals("span", StringComparison.OrdinalIgnoreCase))
                {
                    i = SkipPastClosingTag(s, i + 1, "/span");
                    continue;
                }
                if (name.Equals("ruby", StringComparison.OrdinalIgnoreCase) || name.Equals("/ruby", StringComparison.OrdinalIgnoreCase))
                {
                    var gt = s.IndexOf('>', i);
                    i = gt < 0 ? s.Length : gt + 1;
                    continue;
                }
                sb.Append(s, i, nameEnd - i);
                i = nameEnd;
                mode = 1;
                continue;
            }

            if (mode == 1)
            {
                if (c == '>')
                {
                    sb.Append(c);
                    mode = 0;
                    i++;
                    continue;
                }

                var word = WordAfter(s, i + 1, ">=", out var wordEnd);
                if (word.Equals("style", StringComparison.OrdinalIgnoreCase))
                {
                    i = SkipAttribute(s, i);
                    continue;
                }
                var end = Math.Max(wordEnd, i + 1);
                sb.Append(s, i, end - i);
                i = end;
                continue;
            }

            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    private static int SkipPastClosingTag(string s, int start, string closeName)
    {
        for (var i = start; i < s.Length; i++)
        {
            if (s[i] == '<' && WordAfter(s, i + 1, ">", out _).Equals(closeName, StringComparison.OrdinalIgnoreCase))
            {
                var gt = s.IndexOf('>', i);
                return gt < 0 ? s.Length : gt + 1;
            }
        }
        return s.Length;
    }

    /// <summary>属性 (直前の空白から値の終わりまで) を読み飛ばす。</summary>
    private static int SkipAttribute(string s, int i)
    {
        var st = 0; // 0=名前 1=値の前 2=引用符なし値 3="値" 4='値'
        for (; i < s.Length; i++)
        {
            var ch = s[i];
            switch (st)
            {
                case 0:
                    if (ch == '=')
                    {
                        st = 1;
                    }
                    else if (ch == '>')
                    {
                        return i;
                    }
                    break;
                case 1:
                    if (ch == '"')
                    {
                        st = 3;
                    }
                    else if (ch == '\'')
                    {
                        st = 4;
                    }
                    else if (ch == '>')
                    {
                        return i;
                    }
                    else if (ch != ' ' && ch != '\t')
                    {
                        st = 2;
                    }
                    break;
                case 2:
                    if (ch == ' ' || ch == '\t')
                    {
                        return i + 1;
                    }
                    if (ch == '>')
                    {
                        return i;
                    }
                    break;
                case 3:
                    if (ch == '"')
                    {
                        return i + 1;
                    }
                    break;
                case 4:
                    if (ch == '\'')
                    {
                        return i + 1;
                    }
                    break;
            }
        }
        return i;
    }

    /// <summary>タグの属性 (タグ名, 属性名, 値) を列挙する。コメント内は無視。</summary>
    private static IEnumerable<(string Tag, string Attr, string Value)> EnumerateAttributes(string s)
    {
        var i = 0;
        while (i < s.Length)
        {
            if (At(s, i, "<!-"))
            {
                var end = s.IndexOf("-->", i + 3, StringComparison.Ordinal);
                i = end < 0 ? s.Length : end + 3;
                continue;
            }
            if (s[i] != '<')
            {
                i++;
                continue;
            }

            i++;
            var tag = new StringBuilder();
            while (i < s.Length && (IsIdent(s[i]) || char.IsAsciiDigit(s[i])))
            {
                tag.Append(s[i]);
                i++;
            }

            while (i < s.Length && s[i] != '>')
            {
                if (!IsIdent(s[i]))
                {
                    i++;
                    continue;
                }

                var attr = new StringBuilder();
                while (i < s.Length && s[i] != '=' && s[i] != '>' && !char.IsWhiteSpace(s[i]))
                {
                    attr.Append(s[i]);
                    i++;
                }
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t'))
                {
                    i++;
                }
                if (i >= s.Length || s[i] != '=')
                {
                    continue;
                }

                i++;
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t'))
                {
                    i++;
                }

                var value = new StringBuilder();
                if (i < s.Length && (s[i] == '"' || s[i] == '\''))
                {
                    var q = s[i++];
                    while (i < s.Length && s[i] != q)
                    {
                        value.Append(s[i++]);
                    }
                    i++;
                }
                else
                {
                    while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '>')
                    {
                        value.Append(s[i++]);
                    }
                }
                yield return (tag.ToString(), attr.ToString(), value.ToString());
            }
            i++;
        }
    }

    /// <summary>
    /// リンク・画像の抽出。kind: 1=リンク一覧 HTML, 2=画像一覧 HTML, 3=リンク URL, 4=画像 URL,
    /// 5=リンクと画像の URL, 6=画像 URL (gif/jpg/jpeg/png のみ)。
    /// </summary>
    public static string ExtractLinks(string s, int kind)
    {
        var sb = new StringBuilder();
        if (kind == 1 || kind == 2)
        {
            sb.Append(HtmlHead).Append(BodyHead).Append(TableHead);
        }

        foreach (var (tag, attr, value) in EnumerateAttributes(s.Replace("\r\n", "\n", StringComparison.Ordinal)))
        {
            if (value.Length == 0)
            {
                continue;
            }

            var isLink = tag.Equals("a", StringComparison.OrdinalIgnoreCase) && attr.Equals("href", StringComparison.OrdinalIgnoreCase);
            var isImage = tag.Equals("img", StringComparison.OrdinalIgnoreCase) && attr.Equals("src", StringComparison.OrdinalIgnoreCase);
            if (isLink)
            {
                if (kind == 1)
                {
                    sb.Append("<tr><td><a href=\"").Append(value).Append("\">").Append(value).Append("</a>\n");
                }
                else if (kind == 3 || kind == 5)
                {
                    sb.Append(value).Append('\n');
                }
            }
            else if (isImage)
            {
                if (kind == 2)
                {
                    sb.Append("<tr><td><img src=\"").Append(value).Append("\">").Append(value).Append('\n');
                }
                else if (kind == 4 || kind == 5)
                {
                    sb.Append(value).Append('\n');
                }
                else if (kind == 6)
                {
                    var dot = value.LastIndexOf('.');
                    var ext = dot < 0 ? "" : value[(dot + 1)..];
                    if (ext.Equals("gif", StringComparison.OrdinalIgnoreCase) || ext.Equals("jpg", StringComparison.OrdinalIgnoreCase) ||
                        ext.Equals("jpeg", StringComparison.OrdinalIgnoreCase) || ext.Equals("png", StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append(value).Append('\n');
                    }
                }
            }
        }

        if (kind == 1 || kind == 2)
        {
            sb.Append(TableFoot).Append(BodyFoot);
        }
        return sb.ToString().Replace("\n", "\r\n", StringComparison.Ordinal);
    }
}
