using System.Reflection;

namespace Charu4.Core.Plugins;

/// <summary>
/// 組み込みプラグイン (旧 DLL プラグインの C# 移植版) の一覧。
/// アセンブリ内の <see cref="IMacroPlugin"/> 実装を自動で登録する。
/// </summary>
public static class PluginRegistry
{
    private static readonly Lazy<IReadOnlyList<IMacroPlugin>> Macros = new(() => Discover<IMacroPlugin>());

    public static IReadOnlyList<IMacroPlugin> MacroPlugins => Macros.Value;

    private static IReadOnlyList<T> Discover<T>()
    {
        return typeof(PluginRegistry).Assembly.GetTypes()
            .Where(t => typeof(T).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false } && t.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .Select(t => (T)Activator.CreateInstance(t)!)
            .ToList();
    }

    /// <summary>
    /// "$PLUG-IN&lt;.\plugin\input.dll,..." の DLL 指定 (パス・拡張子付き可) から DLL 名 (拡張子なしのファイル名) を取り出す。
    /// </summary>
    public static string DllNameOf(string dllPath)
    {
        var name = dllPath.Trim().Trim('"').Replace('/', '\\');
        int slash = name.LastIndexOf('\\');
        if (slash >= 0)
        {
            name = name[(slash + 1)..];
        }
        int dot = name.LastIndexOf('.');
        if (dot > 0)
        {
            name = name[..dot];
        }
        return name;
    }

    public static IMacroPlugin? FindMacro(string dllPath)
    {
        var name = DllNameOf(dllPath);
        return MacroPlugins.FirstOrDefault(p => p.DllNames.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)));
    }
}
