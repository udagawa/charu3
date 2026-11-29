using System.Text;

namespace Charu4.Core.Plugins.Macro;

/// <summary>
/// 旧 convText.dll: 変換タイプ番号を指定してテキストを変換する (旧版は PsTxCvtL ライブラリを使用)。
/// </summary>
public sealed class ConvTextPlugin : IMacroPlugin
{
    public string Name => "テキスト変換";

    public IReadOnlyList<string> DllNames { get; } = new[] { "convText" };

    public string Description =>
        "「変換タイプ,テキスト」の形式で指定し、テキストを変換します。変換タイプ:\n" +
        "改行: 111=CRLF→LF 112=CRLF→CR 113=LF→CRLF 114=LF→CR 115=CR→CRLF 116=CR→LF\n" +
        "文字種: 141=英大文字→小文字 142=英小文字→大文字 151=半角→全角 152=全角→半角 " +
        "153=半角カナ→全角カナ 154=全角カナ→半角カナ 155=ひらがな→カタカナ 156=カタカナ→ひらがな\n" +
        "タブ: 171/172/173=空白→タブ(幅2/4/8) 174/175/176=タブ→空白(幅2/4/8)\n" +
        "その他: 211=空行削除 414=Base64デコード 416=Base64エンコード\n" +
        "(漢字コード・罫線・16 進・コメント削除・HTML・uudecode・quoted-printable・MIME ヘッダの変換は廃止しました)\n" +
        "例: $PLUG-IN<.\\plugin\\convText.dll,151,$SEL>$PLUG-IN → 選択文字列を全角に";

    public string Invoke(string argument, PluginContext context)
    {
        if (!TryParseArgument(argument, out var type, out var text))
        {
            return "";
        }

        if (IsRemoved(type))
        {
            context.Host.Warn($"convText: 変換タイプ {type} は廃止しました。");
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

    /// <summary>
    /// Charu3 にあったが廃止した変換タイプ (漢字コード・罫線・16 進・コメント削除・HTML・uudecode・quoted-printable・MIME ヘッダ)。
    /// </summary>
    public static bool IsRemoved(int type) => type is (>= 121 and <= 128) or 161 or 163 or 415 or 143 or 144
        or 212 or 213 or 221 or 231 or 232 or (>= 311 and <= 315) or 321 or 322 or 325 or 326
        or (>= 331 and <= 334) or 341 or 342 or (>= 351 and <= 356) or 411 or 412 or 413;

    /// <summary>変換する。未対応の変換タイプなら null。</summary>
    public static string? Convert(int type, string text)
    {
        return type switch
        {
            111 => ConvertNewlines(text, "\r\n", "\n"),
            112 => ConvertNewlines(text, "\r\n", "\r"),
            113 => text.Replace("\n", "\r\n", StringComparison.Ordinal),
            114 => text.Replace('\n', '\r'),
            115 => text.Replace("\r", "\r\n", StringComparison.Ordinal),
            116 => text.Replace('\r', '\n'),
            141 => MapAscii(text, c => c is >= 'A' and <= 'Z' ? (char)(c + 0x20) : c),
            142 => MapAscii(text, c => c is >= 'a' and <= 'z' ? (char)(c - 0x20) : c),
            151 => KanaWidthConverter.ToZenkaku(text, true, true),
            152 => KanaWidthConverter.ToHankaku(text, true, true),
            153 => KanaWidthConverter.ToZenkaku(text, false, true),
            154 => KanaWidthConverter.ToHankaku(text, false, true),
            155 => KanaWidthConverter.HiraganaToKatakana(text),
            156 => KanaWidthConverter.KatakanaToHiragana(text),
            171 => SpacesToTabs(text, 2),
            172 => SpacesToTabs(text, 4),
            173 => SpacesToTabs(text, 8),
            174 => TabsToSpaces(text, 2),
            175 => TabsToSpaces(text, 4),
            176 => TabsToSpaces(text, 8),
            211 => RemoveBlankLines(text),
            414 => Base64Decode(text),
            416 => System.Convert.ToBase64String(MacroPluginUtil.EncodeLegacy(text)),
            _ => null,
        };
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
