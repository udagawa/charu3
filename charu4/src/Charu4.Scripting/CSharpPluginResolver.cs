using Charu4.Core.Macro;
using Charu4.Core.Plugins;

namespace Charu4.Scripting;

/// <summary>
/// $PLUG-IN&lt;DLL名,引数&gt; の解決。
/// 1. ユーザーの C# プラグイン: 検索フォルダの plugins\&lt;名前&gt;.csx (または DLL 名に .csx を直接指定)
/// 2. 組み込みプラグイン (旧 DLL の C# 移植版)
/// の順に探す。
/// </summary>
public sealed class CSharpPluginResolver : IMacroPluginResolver
{
    private readonly CSharpMacroRunner _runner;
    private readonly Func<PluginContext> _contextFactory;

    /// <param name="contextFactory">組み込みプラグインに渡す PluginContext (Item/Selection 以外) を作る。</param>
    public CSharpPluginResolver(CSharpMacroRunner runner, Func<PluginContext> contextFactory)
    {
        _runner = runner;
        _contextFactory = contextFactory;
    }

    public string? FindScript(string dllPath, PluginContext pc)
    {
        // パス部分は無視して名前だけで plugins フォルダから探す (データから任意の場所の .csx を実行させない)
        var name = PluginRegistry.DllNameOf(dllPath);
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or "..")
        {
            return null;
        }
        // 各検索フォルダ直下の plugins\<名前>.csx だけ (旧 plugin\ フォルダなどは見ない)
        return pc.SearchDirectories.Select(d => Path.Combine(d, "plugins", name + ".csx")).FirstOrDefault(File.Exists);
    }

    public string? Invoke(string dllPath, string argument, MacroContext context)
    {
        var baseCtx = _contextFactory();
        var pc = baseCtx with
        {
            Item = context.Item,
            Selection = context.Selection,
            Clipboard = context.Clipboard,
            WindowTitle = context.WindowTitle,
        };
        if (FindScript(dllPath, pc) is { } script)
        {
            return _runner.RunFile(script, argument, context);
        }
        return PluginRegistry.FindMacro(dllPath)?.Invoke(argument, pc);
    }
}
