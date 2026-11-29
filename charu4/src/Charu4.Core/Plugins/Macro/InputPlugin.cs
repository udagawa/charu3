namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 input.dll: 入力ダイアログを出して入力された文字列に置き換える。</summary>
public sealed class InputPlugin : IMacroPlugin
{
    public string Name => "文字列入力";

    public IReadOnlyList<string> DllNames { get; } = new[] { "input" };

    public string Description =>
        "入力ダイアログを表示し、入力した文字列に置き換えます。引数はダイアログのタイトルです。キャンセル時は空文字列になります。\n" +
        "例: $PLUG-IN<.\\plugin\\input.dll,名前を入力>$PLUG-IN";

    public string Invoke(string argument, PluginContext context)
    {
        return context.Host.InputBox(argument, "") ?? "";
    }
}
