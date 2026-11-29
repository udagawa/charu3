using System.Text;

namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 seline.dll (sline): テキストから指定行を取り出す。</summary>
public sealed class SelinePlugin : IMacroPlugin
{
    public string Name => "行選択";

    public IReadOnlyList<string> DllNames { get; } = new[] { "seline", "sline" };

    public string Description =>
        "「行番号,テキスト」の形式で指定し、テキストの指定行 (1 始まり、改行は含まない) を取り出します。" +
        "行番号が 1 以下なら 1 行目、行数を超えると空文字列になります。\n" +
        "例: $PLUG-IN<.\\plugin\\seline.dll,2,$SEL>$PLUG-IN → 選択文字列の 2 行目";

    public string Invoke(string argument, PluginContext context)
    {
        if (!MacroPluginUtil.TryParseLeadingInt(argument, out var line))
        {
            return "";
        }

        var comma = argument.IndexOf(',');
        if (comma < 0)
        {
            return "";
        }

        var text = argument[(comma + 1)..];
        line--;
        for (var i = 0; i < text.Length; i++)
        {
            if (line <= 0)
            {
                return GetLine(text, i);
            }
            if (text[i] == '\n')
            {
                line--;
            }
        }
        return "";
    }

    private static string GetLine(string text, int start)
    {
        var sb = new StringBuilder();
        for (var i = start; i < text.Length && text[i] != '\n'; i++)
        {
            if (text[i] != '\r')
            {
                sb.Append(text[i]);
            }
        }
        return sb.ToString();
    }
}
