namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 addBR.dll: 改行の前に &lt;br&gt; を付ける。</summary>
public sealed class AddBrPlugin : IMacroPlugin
{
    public string Name => "改行に<br>付加";

    public IReadOnlyList<string> DllNames { get; } = new[] { "addBR" };

    public string Description =>
        "引数のテキストの改行の前に <br> を付けます (CR があれば CR の前、なければ LF の前)。\n" +
        "例: $PLUG-IN<.\\plugin\\addBR.dll,$SEL>$PLUG-IN";

    public string Invoke(string argument, PluginContext context)
    {
        var text = argument.Replace("\r", "<br>\r", StringComparison.Ordinal);
        if (!text.Contains('\r'))
        {
            text = text.Replace("\n", "<br>\n", StringComparison.Ordinal);
        }
        return text;
    }
}
