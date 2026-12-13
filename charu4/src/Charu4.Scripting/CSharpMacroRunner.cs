using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Charu4.Core.Macro;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace Charu4.Scripting;

/// <summary>
/// &lt;charuCS&gt; ブロックを Roslyn Scripting で実行する。
/// 戻り値 (return した値 / 最後の式) を文字列化して返す。null は空文字。
/// コンパイル結果はコードのハッシュでキャッシュする。
/// </summary>
public sealed class CSharpMacroRunner : ICSharpMacroRunner
{
    public static readonly string[] DefaultImports =
    {
        "System", "System.IO", "System.Linq", "System.Text", "System.Text.RegularExpressions",
        "System.Collections.Generic", "System.Net.Http", "System.Globalization", "System.Threading.Tasks",
    };

    private readonly IScriptActions _actions;
    private readonly ScriptOptions _options;
    private readonly ConcurrentDictionary<string, ScriptRunner<object>> _cache = new();

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    public CSharpMacroRunner(IScriptActions actions)
    {
        _actions = actions;
        _options = ScriptOptions.Default
            .WithImports(DefaultImports)
            .WithReferences(new[]
            {
                typeof(object).Assembly, typeof(Enumerable).Assembly, typeof(System.Text.RegularExpressions.Regex).Assembly,
                typeof(HttpClient).Assembly, typeof(System.Diagnostics.Process).Assembly, typeof(System.ComponentModel.Component).Assembly,
                typeof(ScriptGlobals).Assembly, typeof(MacroContext).Assembly,
            }.Select(a => ReferenceOf(a)))
            .WithOptimizationLevel(OptimizationLevel.Release)
            .WithEmitDebugInformation(false);
    }

    /// <summary>コンパイルのみ行いエラーを返す (編集ダイアログの検証用)。</summary>
    public IReadOnlyList<string> Validate(string code)
    {
        var script = CSharpScript.Create<object>(code, _options, typeof(ScriptGlobals));
        return script.Compile().Where(d => d.Severity == DiagnosticSeverity.Error).Select(Format).ToList();
    }

    public string Run(string code, MacroContext context)
    {
        return Run(code, context, "");
    }

    /// <summary>
    /// C# プラグインファイル (*.csx) を実行する。$PLUG-IN&lt;名前,引数&gt; の引数は <c>Arg</c> で受け取れる。
    /// ファイルの更新日時が変わったら再コンパイルする。
    /// </summary>
    public string RunFile(string path, string argument, MacroContext context)
    {
        var code = File.ReadAllText(path);
        return Run(code, context, argument, Path.GetDirectoryName(Path.GetFullPath(path)) ?? "");
    }

    public string Run(string code, MacroContext context, string argument, string scriptDir = "")
    {
        var runner = _cache.GetOrAdd(Hash(code), _ => Compile(code));
        var timeout = TimeoutOf(code) ?? Timeout;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.Cancellation);
        cts.CancelAfter(timeout);
        var globals = new ScriptGlobals(context, _actions, argument, scriptDir, cts.Token);
        Task<object> task;
        try
        {
            task = Task.Run(() => runner(globals, cts.Token), cts.Token);
            if (!task.Wait(timeout, context.Cancellation))
            {
                cts.Cancel();
                throw new MacroScriptException($"C# マクロがタイムアウトしました ({timeout.TotalSeconds:0.#} 秒)");
            }
        }
        catch (AggregateException ae) when (ae.InnerException is not null)
        {
            throw new MacroScriptException($"C# マクロの実行中にエラーが発生しました。\n{ae.InnerException.Message}", ae.InnerException);
        }
        return task.Result switch
        {
            null => "",
            string s => s,
            IEnumerable<string> lines => string.Join("\r\n", lines),
            var o => Convert.ToString(o, System.Globalization.CultureInfo.CurrentCulture) ?? "",
        };
    }

    /// <summary>許可する最長のタイムアウト。</summary>
    public static readonly TimeSpan MaxTimeout = TimeSpan.FromMinutes(10);

    private static readonly System.Text.RegularExpressions.Regex TimeoutDirective =
        new(@"^\s*//\s*charu4:\s*timeout\s*=\s*(\d+)\s*$", System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// スクリプト中の <c>// charu4: timeout=秒</c> で既定 (5 秒) より長いタイムアウトを指定できる (最長 10 分)。
    /// AI の呼び出しなど時間のかかるプラグイン用。
    /// </summary>
    public static TimeSpan? TimeoutOf(string code)
    {
        var m = TimeoutDirective.Match(code);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out int sec) || sec <= 0)
        {
            return null;
        }
        var t = TimeSpan.FromSeconds(sec);
        return t > MaxTimeout ? MaxTimeout : t;
    }

    private ScriptRunner<object> Compile(string code)
    {
        var script = CSharpScript.Create<object>(code, _options, typeof(ScriptGlobals));
        var errors = script.Compile().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new MacroScriptException("C# マクロのコンパイルエラー:\n" + string.Join("\n", errors.Select(Format)));
        }

        return script.CreateDelegate();
    }

    private static string Format(Diagnostic d)
    {
        var pos = d.Location.GetLineSpan().StartLinePosition;
        return $"({pos.Line + 1},{pos.Character + 1}) {d.Id}: {d.GetMessage()}";
    }

    /// <summary>
    /// スクリプトのコンパイルで参照するアセンブリ。単一ファイルの exe に入れたアセンブリはファイルが無い
    /// (Location が空) ので、読み込み済みのメタデータから参照を作る。
    /// </summary>
    /// <param name="fromMemory">ファイルがあってもメモリから作る (テスト用)。</param>
    public static unsafe MetadataReference ReferenceOf(System.Reflection.Assembly assembly, bool fromMemory = false)
    {
        // IL3000 (単一ファイルでは Location が空): 空ならメモリから作るので問題ない
#pragma warning disable IL3000
        if (!fromMemory && !string.IsNullOrEmpty(assembly.Location))
        {
            return MetadataReference.CreateFromFile(assembly.Location);
        }
#pragma warning restore IL3000
        if (!System.Reflection.Metadata.AssemblyExtensions.TryGetRawMetadata(assembly, out byte* blob, out int length))
        {
            throw new InvalidOperationException($"アセンブリのメタデータを読めません: {assembly.FullName}");
        }
        // blob は assembly が読み込まれている間 (= プロセスの終了まで) 有効
        return AssemblyMetadata.Create(ModuleMetadata.CreateFromMetadata((nint)blob, length)).GetReference();
    }

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
}
