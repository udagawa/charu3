using System.Text;

namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 URLencode.dll: 文字列を URL エンコード (全バイトを %xx) する。</summary>
public sealed class UrlEncodePlugin : IMacroPlugin
{
    private const string CharsetPrefix = "charset=";

    public string Name => "URL エンコード";

    public IReadOnlyList<string> DllNames { get; } = new[] { "URLencode" };

    public string Description =>
        "引数のテキストを URL エンコードします。旧版と同じく英数字も含めて全バイトを %xx (小文字 16 進) にします。" +
        "既定の文字コードは UTF-8 です (旧版は Shift_JIS)。先頭に「charset=文字コード名,」を付けると文字コードを指定できます (shift_jis, euc-jp, iso-2022-jp など)。\n" +
        "例: $PLUG-IN<.\\plugin\\URLencode.dll,$SEL>$PLUG-IN / $PLUG-IN<.\\plugin\\URLencode.dll,charset=shift_jis,$SEL>$PLUG-IN";

    public string Invoke(string argument, PluginContext context)
    {
        // 今の Web はほぼ UTF-8 なので既定は UTF-8 (旧 DLL は ANSI = Shift_JIS)
        Encoding encoding = new UTF8Encoding(false);
        var text = argument;
        if (argument.StartsWith(CharsetPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var comma = argument.IndexOf(',');
            if (comma > 0)
            {
                var name = argument[CharsetPrefix.Length..comma].Trim();
                try
                {
                    encoding = MacroPluginUtil.GetEncoding(name);
                    text = argument[(comma + 1)..];
                }
                catch (ArgumentException)
                {
                    context.Host.Warn($"URLencode: 文字コード {name} は使えません。");
                    return "";
                }
            }
        }

        var sb = new StringBuilder();
        foreach (var b in encoding.GetBytes(text))
        {
            sb.Append('%').Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
