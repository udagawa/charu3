using System.Globalization;

namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 countText.dll: 引数の文字数を返す。</summary>
public sealed class CountTextPlugin : IMacroPlugin
{
    public string Name => "文字数カウント";

    public IReadOnlyList<string> DllNames { get; } = new[] { "countText" };

    public string Description =>
        "引数の文字数 (UTF-16 単位、改行も 1 文字ずつ数える) に置き換えます。\n" +
        "例: $PLUG-IN<.\\plugin\\countText.dll,$SEL>$PLUG-IN → 選択文字列の文字数";

    public string Invoke(string argument, PluginContext context)
    {
        return argument.Length.ToString(CultureInfo.InvariantCulture);
    }
}
