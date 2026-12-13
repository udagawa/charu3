using Charu4.Core.Macro;
using Charu4.Scripting;

namespace Charu4.Core.Tests;

public class CSharpMacroTests
{
    private sealed class Actions : IScriptActions
    {
        public List<string> Log { get; } = new();
        public void SendKeys(string keyMacro)
        {
            Log.Add("keys:" + keyMacro);
        }
        public void Shell(string commandLine)
        {
            Log.Add("shell:" + commandLine);
        }
        public void Open(string target)
        {
            Log.Add("open:" + target);
        }
    }

    private sealed class Host : IMacroHost
    {
        public void ShellOpen(string target)
        {
        }
        public void RunCommand(string commandLine)
        {
        }
        public void Warn(string message)
        {
        }
    }

    private static readonly MacroContext Ctx = new("line1\r\nline2", "clip", null, "メモ帳", new DateTime(2025, 1, 2));

    [Fact]
    public void Expression_And_Statements()
    {
        var actions = new Actions();
        var engine = new MacroEngine(new Host()) { CSharpRunner = new CSharpMacroRunner(actions) };
        var r = engine.Expand("[<charuCS>Now.ToString(\"yyyy-MM-dd\")</charuCS>]"
            + "<charuCS>var n = Sel.Split(\"\\r\\n\").Length; Keys.Send(\"enter\"); return $\"{n}:{Clip}:{WindowTitle}\";</charuCS>", Ctx);
        Assert.Equal("[2025-01-02]2:clip:メモ帳", r);
        Assert.Equal(new[] { "keys:enter" }, actions.Log);
    }

    [Fact]
    public void CompileError_IsReported()
    {
        var runner = new CSharpMacroRunner(new Actions());
        var ex = Assert.Throws<MacroScriptException>(() => runner.Run("this is not C#", Ctx));
        Assert.Contains("コンパイルエラー", ex.Message);
        Assert.NotEmpty(runner.Validate("int x = ;"));
        Assert.Empty(runner.Validate("Sel.ToUpper()"));
    }

    /// <summary>
    /// 単一ファイルの exe ではアセンブリのファイルが無いので、読み込み済みのメタデータから参照を作る。
    /// ファイルを使わない参照だけで、マクロのグローバル (ScriptGlobals / MacroContext) を使うコードがコンパイルできること。
    /// </summary>
    [Fact]
    public void ReferenceOf_FromMemory_CanCompile()
    {
        _ = new CSharpMacroRunner(new Actions()).Validate("Sel");
        var refs = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic)
            .Select(a => CSharpMacroRunner.ReferenceOf(a, fromMemory: true));
        var tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(
            "public static class T { public static string F(Charu4.Scripting.ScriptGlobals g, Charu4.Core.Macro.MacroContext c) => g.Sel + c.Clipboard; }");
        var comp = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("t", new[] { tree }, refs,
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary));
        using var ms = new MemoryStream();
        var result = comp.Emit(ms);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
    }

    [Theory]
    [InlineData("// charu4: timeout=120\nreturn 1;", 120)]
    [InlineData("var x = 1;\n  //charu4:TIMEOUT = 30\nreturn x;", 30)]
    [InlineData("// charu4: timeout=99999", 600)]
    [InlineData("return 1; // charu4: timeout=10", -1)]
    [InlineData("// charu4: timeout=0", -1)]
    public void TimeoutDirective(string code, int expectedSeconds)
    {
        var t = CSharpMacroRunner.TimeoutOf(code);
        Assert.Equal(expectedSeconds < 0 ? null : TimeSpan.FromSeconds(expectedSeconds), t);
    }

    [Fact]
    public void TimeoutDirective_ExtendsTimeout()
    {
        var runner = new CSharpMacroRunner(new Actions()) { Timeout = TimeSpan.FromMilliseconds(100) };
        Assert.Equal("ok", runner.Run("// charu4: timeout=5\nawait Task.Delay(300); return \"ok\";", Ctx));
    }

    [Fact]
    public void Cancel_StopsWaitingAndReachesScript()
    {
        var runner = new CSharpMacroRunner(new Actions());
        using var cts = new CancellationTokenSource(200);
        var ctx = Ctx with { Cancellation = cts.Token };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.ThrowsAny<OperationCanceledException>(() => runner.Run("await Task.Delay(10000, Cancel); return 1;", ctx));
        Assert.True(sw.ElapsedMilliseconds < 3000);
    }

    [Fact]
    public void Timeout_IsReported()
    {
        var runner = new CSharpMacroRunner(new Actions()) { Timeout = TimeSpan.FromMilliseconds(300) };
        Assert.Throws<MacroScriptException>(() => runner.Run("while (true) { }", Ctx));
    }
}
