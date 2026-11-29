namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 addQuotation.dll: 各行の先頭に引用符を付ける。</summary>
public sealed class AddQuotationPlugin : IMacroPlugin
{
    public string Name => "引用符付加";

    public IReadOnlyList<string> DllNames { get; } = new[] { "addQuotation" };

    public string Description =>
        "「引用符,テキスト」の形式で指定し、テキストの各行の先頭に引用符を付けます。カンマがない場合は空文字列になります。\n" +
        "例: $PLUG-IN<.\\plugin\\addQuotation.dll,> ,$CLIP>$PLUG-IN → 各行の先頭に「> 」を付加";

    public string Invoke(string argument, PluginContext context)
    {
        var comma = argument.IndexOf(',');
        if (comma < 0 || comma >= 256)
        {
            return "";
        }

        var quotation = argument[..comma];
        var text = quotation + argument[(comma + 1)..];
        return text.Replace("\n", "\n" + quotation, StringComparison.Ordinal);
    }
}
