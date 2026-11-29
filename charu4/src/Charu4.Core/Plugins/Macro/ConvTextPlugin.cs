using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Charu4.Core.Plugins.Macro;

/// <summary>
/// 旧 convText.dll: 変換タイプ番号を指定してテキストを変換する (旧版は PsTxCvtL ライブラリを使用)。
/// </summary>
public sealed class ConvTextPlugin : IMacroPlugin
{
    public string Name => "テキスト変換";

    public IReadOnlyList<string> DllNames { get; } = new[] { "convText" };

    public string Description =>
        "「変換タイプ,テキスト」の形式で指定し、テキストを変換します。変換タイプ (111〜416):\n" +
        "改行: 111=CRLF→LF 112=CRLF→CR 113=LF→CRLF 114=LF→CR 115=CR→CRLF 116=CR→LF\n" +
        "漢字コード: 121=SJIS→EUC 122=SJIS→JIS 123=SJIS→JIS(07/08) 124=EUC→SJIS 125=EUC→JIS 126=EUC→JIS(07/08) " +
        "127=JIS→SJIS 128=JIS→EUC 161=Windows→UNIX(SJIS→EUC,CR削除) 163=UNIX→Windows(EUC→SJIS,LF→CRLF)\n" +
        "文字種: 141=英大文字→小文字 142=英小文字→大文字 143/144=罫線(変換なし) 151=半角→全角 152=全角→半角 " +
        "153=半角カナ→全角カナ 154=全角カナ→半角カナ 155=ひらがな→カタカナ 156=カタカナ→ひらがな\n" +
        "タブ: 171/172/173=空白→タブ(幅2/4/8) 174/175/176=タブ→空白(幅2/4/8)\n" +
        "行・コード: 211=空行削除 212=16進文字列→テキスト 213=16進ダンプ 221=;コメント削除 231=C/C++コメント削除 232=//コメントを/* */に\n" +
        "HTML: 311/312=タグを大文字/小文字に 313=<>&をエスケープ 314=<>&\"をエスケープ 315=<>&\"空白をエスケープ " +
        "321=HTML→テキスト 322=HTML→テキスト(<br>を改行) 325=テキスト→HTML(pre) 326=テキスト→HTML(表) " +
        "331=表→CSV 332=CSV→表 333=表→TSV 334=TSV→表 341=コメント削除 342=style属性/span/ruby/コメント削除 " +
        "351=リンク一覧HTML 352=画像一覧HTML 353=リンクURL 354=画像URL 355=リンクと画像のURL 356=画像URL(gif/jpg/png)\n" +
        "エンコード: 411=uudecode 412=quoted-printableデコード 413=MIMEヘッダデコード 414=Base64デコード 415=SJIS→JIS 416=Base64エンコード\n" +
        "例: $PLUG-IN<.\\plugin\\convText.dll,151,$SEL>$PLUG-IN → 選択文字列を全角に";

    public string Invoke(string argument, PluginContext context)
    {
        if (!TryParseArgument(argument, out var type, out var text))
        {
            return "";
        }

        var result = Convert(type, text);
        if (result == null)
        {
            context.Host.Warn("convText: 変換タイプが不正です。");
            return "";
        }
        return result;
    }

    /// <summary><c>sscanf("%d,%s")</c> が 2 を返す条件 (数値の直後にカンマ、その後に空白以外の文字) を再現する。</summary>
    private static bool TryParseArgument(string argument, out int type, out string text)
    {
        type = 0;
        text = "";
        if (!MacroPluginUtil.TryParseLeadingInt(argument, out type))
        {
            return false;
        }

        var i = 0;
        while (i < argument.Length && char.IsWhiteSpace(argument[i]))
        {
            i++;
        }
        if (i < argument.Length && (argument[i] == '+' || argument[i] == '-'))
        {
            i++;
        }
        while (i < argument.Length && char.IsAsciiDigit(argument[i]))
        {
            i++;
        }
        if (i >= argument.Length || argument[i] != ',')
        {
            return false;
        }

        text = argument[(i + 1)..];
        return text.Any(c => !char.IsWhiteSpace(c));
    }

    /// <summary>変換する。未対応の変換タイプなら null。</summary>
    public static string? Convert(int type, string text)
    {
        var ansi = MacroPluginUtil.Ansi;
        return type switch
        {
            111 => ConvertNewlines(text, "\r\n", "\n"),
            112 => ConvertNewlines(text, "\r\n", "\r"),
            113 => text.Replace("\n", "\r\n", StringComparison.Ordinal),
            114 => text.Replace('\n', '\r'),
            115 => text.Replace("\r", "\r\n", StringComparison.Ordinal),
            116 => text.Replace('\r', '\n'),
            121 => Bytes(text, JisCodeConverter.SjisToEuc),
            122 or 415 => Bytes(text, b => JisCodeConverter.SjisToJis(b, JisCodeConverter.JisStyle.Escape)),
            123 => Bytes(text, b => JisCodeConverter.SjisToJis(b, JisCodeConverter.JisStyle.BelBs)),
            124 => Bytes(text, JisCodeConverter.EucToSjis),
            125 => Bytes(text, b => JisCodeConverter.EucToJis(b, JisCodeConverter.JisStyle.Escape)),
            126 => Bytes(text, b => JisCodeConverter.EucToJis(b, JisCodeConverter.JisStyle.BelBs)),
            127 => Bytes(text, b => JisCodeConverter.JisToSjisOrEuc(b, false)),
            128 => Bytes(text, b => JisCodeConverter.JisToSjisOrEuc(b, true)),
            141 => MapAscii(text, c => c is >= 'A' and <= 'Z' ? (char)(c + 0x20) : c),
            142 => MapAscii(text, c => c is >= 'a' and <= 'z' ? (char)(c - 0x20) : c),
            143 or 144 => text,
            151 => KanaWidthConverter.ToZenkaku(text, true, true),
            152 => KanaWidthConverter.ToHankaku(text, true, true),
            153 => KanaWidthConverter.ToZenkaku(text, false, true),
            154 => KanaWidthConverter.ToHankaku(text, false, true),
            155 => KanaWidthConverter.HiraganaToKatakana(text),
            156 => KanaWidthConverter.KatakanaToHiragana(text),
            161 => Bytes(text.Replace("\r", "", StringComparison.Ordinal), JisCodeConverter.SjisToEuc),
            163 => Bytes(text, JisCodeConverter.EucToSjis).Replace("\n", "\r\n", StringComparison.Ordinal),
            171 => SpacesToTabs(text, 2),
            172 => SpacesToTabs(text, 4),
            173 => SpacesToTabs(text, 8),
            174 => TabsToSpaces(text, 2),
            175 => TabsToSpaces(text, 4),
            176 => TabsToSpaces(text, 8),
            211 => RemoveBlankLines(text),
            212 => HexToText(text),
            213 => HexDump(MacroPluginUtil.EncodeLegacy(text)),
            221 => RemoveSemicolonComments(text),
            231 => RemoveCComments(text),
            232 => LineCommentsToBlock(text),
            311 => HtmlTextConverter.TagCase(text, true),
            312 => HtmlTextConverter.TagCase(text, false),
            313 => HtmlTextConverter.Escape(text, 7),
            314 => HtmlTextConverter.Escape(text, 15),
            315 => HtmlTextConverter.Escape(text, 31),
            321 => HtmlTextConverter.HtmlToText(text, false),
            322 => HtmlTextConverter.HtmlToText(text, true),
            325 => HtmlTextConverter.TextToHtmlPre(text),
            326 => HtmlTextConverter.TextToHtmlTable(text),
            331 => HtmlTextConverter.HtmlTableToSeparated(text, ","),
            332 => HtmlTextConverter.SeparatedToHtmlTable(text, ','),
            333 => HtmlTextConverter.HtmlTableToSeparated(text, "\t"),
            334 => HtmlTextConverter.SeparatedToHtmlTable(text, '\t'),
            341 => HtmlTextConverter.RemoveComments(text),
            342 => HtmlTextConverter.CleanTags(text),
            >= 351 and <= 356 => HtmlTextConverter.ExtractLinks(text, type - 350),
            411 => UuDecode(text),
            412 => QuotedPrintableDecode(text),
            413 => MimeHeaderDecode(text),
            414 => Base64Decode(text),
            416 => System.Convert.ToBase64String(MacroPluginUtil.EncodeLegacy(text)),
            _ => null,
        };
    }

    /// <summary>cp932 のバイト列として変換し、結果も cp932 として文字列に戻す (旧版と同じ)。</summary>
    private static string Bytes(string text, Func<byte[], byte[]> f)
    {
        return MacroPluginUtil.Ansi.GetString(f(MacroPluginUtil.Ansi.GetBytes(text)));
    }

    private static string MapAscii(string text, Func<char, char> f)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = f(chars[i]);
        }
        return new string(chars);
    }

    /// <summary>111/112: CRLF だけを置き換える (末尾の単独 CR は旧版同様に削除)。</summary>
    private static string ConvertNewlines(string text, string from, string to)
    {
        var s = text.Replace(from, to, StringComparison.Ordinal);
        return text.EndsWith('\r') ? s[..^1] : s;
    }

    private static string SpacesToTabs(string text, int width)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var line in MacroPluginUtil.SplitLinesKeepLf(text))
        {
            var col = 0;
            var i = 0;
            while (i < line.Length)
            {
                var c = line[i];
                if (c == ' ')
                {
                    var stop = col - col % width + width;
                    var n = stop - col;
                    var allSpaces = n > 1 && i + n <= line.Length && line.AsSpan(i, n).IndexOfAnyExcept(' ') < 0;
                    if (allSpaces)
                    {
                        sb.Append('\t');
                        i += n;
                        col = stop;
                    }
                    else
                    {
                        sb.Append(' ');
                        i++;
                        col++;
                    }
                    continue;
                }

                col += c == '\t' ? width - col % width : MacroPluginUtil.AnsiWidth(c);
                sb.Append(c);
                i++;
            }
        }
        return sb.ToString();
    }

    private static string TabsToSpaces(string text, int width)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var line in MacroPluginUtil.SplitLinesKeepLf(text))
        {
            var col = 0;
            foreach (var c in line)
            {
                if (c == '\t')
                {
                    var n = width - col % width;
                    sb.Append(' ', n);
                    col += n;
                }
                else
                {
                    sb.Append(c);
                    col += MacroPluginUtil.AnsiWidth(c);
                }
            }
        }
        return sb.ToString();
    }

    private static string RemoveBlankLines(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var line in MacroPluginUtil.SplitLinesKeepLf(text))
        {
            if (line.AsSpan().IndexOfAnyExcept(" \t\r\n") >= 0)
            {
                sb.Append(line);
            }
        }
        return sb.ToString();
    }

    private static string HexToText(string text)
    {
        var bytes = new List<byte>();
        foreach (var line in MacroPluginUtil.SplitLinesKeepLf(text))
        {
            var value = 0;
            var count = 0;
            foreach (var c in line)
            {
                if (!Uri.IsHexDigit(c))
                {
                    continue;
                }
                value = (value << 4) | int.Parse(c.ToString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                if (++count == 2)
                {
                    bytes.Add((byte)value);
                    value = 0;
                    count = 0;
                }
            }
        }
        return MacroPluginUtil.DecodeAuto(bytes.ToArray());
    }

    private static string HexDump(byte[] data)
    {
        static bool IsLead(byte b) => (b >= 0x81 && b <= 0x9F) || (b >= 0xE0 && b <= 0xFC);
        static bool IsTrail(byte b) => (b >= 0x40 && b <= 0x7E) || (b >= 0x80 && b <= 0xFC);

        var outBytes = new List<byte>();
        void Put(string s) => outBytes.AddRange(Encoding.ASCII.GetBytes(s));
        for (var offset = 0; offset < data.Length; offset += 16)
        {
            var n = Math.Min(16, data.Length - offset);
            Put(offset.ToString("X8", CultureInfo.InvariantCulture) + "*");
            for (var j = 0; j < 16; j++)
            {
                Put(j < n ? " " + data[offset + j].ToString("X2", CultureInfo.InvariantCulture) : "   ");
                if (j == 7)
                {
                    Put(" -");
                }
            }
            Put(" *");
            for (var j = 0; j < 16; j++)
            {
                if (j >= n)
                {
                    Put(" ");
                    continue;
                }
                var b = data[offset + j];
                if ((b >= 0x20 && b <= 0x7E) || (b >= 0xA1 && b <= 0xDF))
                {
                    outBytes.Add(b);
                }
                else if (IsLead(b) && offset + j + 1 < data.Length && IsTrail(data[offset + j + 1]))
                {
                    outBytes.Add(b);
                    outBytes.Add(data[offset + j + 1]);
                    j++;
                }
                else
                {
                    Put(".");
                }
            }
            Put("*\n");
        }
        return MacroPluginUtil.Ansi.GetString(outBytes.ToArray());
    }

    private static string RemoveSemicolonComments(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var line in MacroPluginUtil.SplitLinesKeepLf(text))
        {
            var pos = -1;
            var bytes = 0;
            for (var i = 0; i < line.Length && bytes < 256; i++)
            {
                if (line[i] == ';' || line[i] == '\n')
                {
                    pos = i;
                    break;
                }
                bytes += MacroPluginUtil.AnsiWidth(line[i]);
            }
            if (pos < 0)
            {
                if (bytes >= 256)
                {
                    continue;
                }
                pos = line.Length;
            }
            if (line.AsSpan(0, pos).IndexOfAnyExcept(" \t") < 0)
            {
                continue;
            }
            sb.Append(line, 0, pos).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>231: C/C++ のコメントを削除する (文字列リテラル内は残す。コメント内の改行は LF として残す)。</summary>
    private static string RemoveCComments(string s)
    {
        var sb = new StringBuilder(s.Length);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i++];
            if (c == '\\')
            {
                sb.Append(c);
                if (i < s.Length && s[i] == '"')
                {
                    sb.Append(s[i++]);
                }
            }
            else if (c == '"')
            {
                i = CopyString(s, i, sb);
            }
            else if (c == '/' && i < s.Length && s[i] == '*')
            {
                i++;
                while (i < s.Length)
                {
                    var e = s[i++];
                    if (e == '*' && i < s.Length && s[i] == '/')
                    {
                        i++;
                        break;
                    }
                    if (e == '\n')
                    {
                        sb.Append('\n');
                    }
                }
            }
            else if (c == '/' && i < s.Length && s[i] == '/')
            {
                while (i < s.Length && s[i] != '\n')
                {
                    i++;
                }
                if (i < s.Length)
                {
                    sb.Append('\n');
                    i++;
                }
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    /// <summary>232: // コメントを /* */ に変える。</summary>
    private static string LineCommentsToBlock(string s)
    {
        var sb = new StringBuilder(s.Length + 16);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i++];
            if (c == '\\')
            {
                sb.Append(c);
                if (i < s.Length && s[i] == '"')
                {
                    sb.Append(s[i++]);
                }
            }
            else if (c == '"')
            {
                i = CopyString(s, i, sb);
            }
            else if (c == '/' && i < s.Length && s[i] == '/')
            {
                i++;
                sb.Append("/*");
                while (i < s.Length && s[i] != '\r' && s[i] != '\n')
                {
                    sb.Append(s[i++]);
                }
                if (i < s.Length)
                {
                    sb.Append("*/").Append(s[i++]);
                }
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    /// <summary>開き " の直後から閉じ " までをコピーし、次の位置を返す。</summary>
    private static int CopyString(string s, int i, StringBuilder sb)
    {
        sb.Append('"');
        while (i < s.Length)
        {
            var e = s[i++];
            sb.Append(e);
            if (e == '\\' && i < s.Length)
            {
                sb.Append(s[i++]);
            }
            else if (e == '"')
            {
                break;
            }
        }
        return i;
    }

    private static string UuDecode(string text)
    {
        var bytes = new List<byte>();
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var li = 1; li < lines.Length; li++)
        {
            var line = lines[li];
            if (line.Length == 0 || line[0] == '\r' || line == "end")
            {
                break;
            }
            var len = (line[0] - 0x20) & 0x3F;
            var decoded = new List<byte>();
            for (var p = 1; p < line.Length; p += 4)
            {
                int C(int k) => p + k < line.Length ? (line[p + k] - 0x20) & 0x3F : 0;
                decoded.Add((byte)((C(0) << 2) | (C(1) >> 4)));
                decoded.Add((byte)((C(1) << 4) | (C(2) >> 2)));
                decoded.Add((byte)((C(2) << 6) | C(3)));
            }
            bytes.AddRange(decoded.Take(len));
        }
        return MacroPluginUtil.DecodeAuto(bytes.ToArray());
    }

    private static string QuotedPrintableDecode(string text)
    {
        return MacroPluginUtil.DecodeAuto(QuotedPrintableBytes(text)).Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static byte[] QuotedPrintableBytes(string text)
    {
        var bytes = new List<byte>();
        var s = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '=' && i + 1 < s.Length && s[i + 1] == '\n')
            {
                i++;
                continue;
            }
            if (s[i] == '=' && i + 2 < s.Length && Uri.IsHexDigit(s[i + 1]) && Uri.IsHexDigit(s[i + 2]))
            {
                bytes.Add(byte.Parse(s.AsSpan(i + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                i += 2;
                continue;
            }
            bytes.AddRange(MacroPluginUtil.EncodeLegacy(s[i].ToString()));
        }
        return bytes.ToArray();
    }

    private static readonly Regex EncodedWord = new(@"=\?([^?\s]+)\?([BbQq])\?([^?\s]*)\?=(?:[ \t]*\r?\n?[ \t]+(?==\?))?", RegexOptions.Compiled);

    /// <summary>413: MIME ヘッダ (=?ISO-2022-JP?B?...?= など) をデコードする。生の JIS (ESC) もデコードする。</summary>
    private static string MimeHeaderDecode(string text)
    {
        if (text.Contains('\x1b'))
        {
            text = MacroPluginUtil.GetEncoding(50221).GetString(MacroPluginUtil.Ansi.GetBytes(text));
        }
        return EncodedWord.Replace(text, m =>
        {
            try
            {
                var enc = MacroPluginUtil.GetEncoding(m.Groups[1].Value);
                byte[] data;
                if (m.Groups[2].Value is "B" or "b")
                {
                    data = DecodeBase64Lenient(m.Groups[3].Value);
                }
                else
                {
                    data = QuotedPrintableBytes(m.Groups[3].Value.Replace('_', ' '));
                }
                return enc.GetString(data);
            }
            catch (ArgumentException)
            {
                return m.Value;
            }
        });
    }

    private static byte[] DecodeBase64Lenient(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (char.IsAsciiLetterOrDigit(c) || c == '+' || c == '/')
            {
                sb.Append(c);
            }
        }
        while (sb.Length % 4 != 0)
        {
            if (sb.Length % 4 == 1)
            {
                sb.Length--;
                continue;
            }
            sb.Append('=');
        }
        return System.Convert.FromBase64String(sb.ToString());
    }

    private static string Base64Decode(string text) => MacroPluginUtil.DecodeAuto(DecodeBase64Lenient(text));
}
