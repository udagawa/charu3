namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 test.dll: 動作確認用。固定のマクロ文字列を返す。</summary>
public sealed class TestPlugin : IMacroPlugin
{
    /// <summary>旧 test.dll が返していた文字列。</summary>
    public const string Result = "<charuMACRO>$PLUG-IN<.\\plugin\\LineMod.dll,,$CLIP,,>,,,,,1,,0,$SEL>$PLUG-IN</charuMACRO>";

    public string Name => "テスト";

    public IReadOnlyList<string> DllNames { get; } = new[] { "test" };

    public string Description =>
        "動作確認用のプラグインです。引数に関係なく固定の文字列「" + Result + "」を返します (返した文字列はマクロとして再展開されません)。\n" +
        "例: $PLUG-IN<.\\plugin\\test.dll,>$PLUG-IN";

    public string Invoke(string argument, PluginContext context)
    {
        return Result;
    }
}
