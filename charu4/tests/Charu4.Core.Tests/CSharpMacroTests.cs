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

    [Fact]
    public void Timeout_IsReported()
    {
        var runner = new CSharpMacroRunner(new Actions()) { Timeout = TimeSpan.FromMilliseconds(300) };
        Assert.Throws<MacroScriptException>(() => runner.Run("while (true) { }", Ctx));
    }
}
