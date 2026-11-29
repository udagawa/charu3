using Charu4.Core.Macro;
using Charu4.Core.Plugins;
using Charu4.Scripting;

namespace Charu4.Core.Tests;

public class PluginDispatchTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4plug").FullName;
    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch
        {
        }
    }

    private sealed class Host : IMacroHost, IPluginHost, IScriptActions
    {
        public List<string> Warnings { get; } = new();
        public void ShellOpen(string target)
        {
        }
        public void RunCommand(string commandLine)
        {
        }
        public void Warn(string message)
        {
            Warnings.Add(message);
        }
        public string? InputBox(string title, string defaultText)
        {
            return "入力:" + title;
        }
        public void SendMessageToTarget(bool post, bool toFocus, uint msg, nuint wParam, nint lParam)
        {
        }
        public void SendKeys(string keyMacro)
        {
        }
        public void Shell(string commandLine)
        {
        }
        public void Open(string target)
        {
        }
    }

    private (MacroEngine Engine, Host Host) Create()
    {
        var host = new Host();
        var runner = new CSharpMacroRunner(host);
        var engine = new MacroEngine(host)
        {
            CSharpRunner = runner,
            Plugins = new CSharpPluginResolver(runner, () => new PluginContext(null, "", "", "", host, new[] { _dir })),
        };
        return (engine, host);
    }

    private static MacroContext Ctx(string sel = "") => new(sel, "", null, "", DateTime.Now);

    [Fact]
    public void DllNameOf_StripsPathAndExtension()
    {
        Assert.Equal("input", PluginRegistry.DllNameOf(@".\plugin\input.dll"));
        Assert.Equal("URLencode", PluginRegistry.DllNameOf("URLencode"));
        Assert.Equal("my", PluginRegistry.DllNameOf("plugins/my.csx"));
    }

    [Fact]
    public void UserCSharpPlugin_IsCalledWithArg_AndResultIsNotReinterpreted()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "plugins"));
        File.WriteAllText(Path.Combine(_dir, "plugins", "shout.csx"), "Arg.ToUpper() + \"!<charuMACRO>$Y</charuMACRO>\"");
        var (engine, host) = Create();
        var r = engine.Expand("<charuMACRO>[$PLUG-IN<.\\plugin\\shout.dll,hello>$PLUG-IN]</charuMACRO>", Ctx());
        Assert.Equal("[HELLO!<charuMACRO>$Y</charuMACRO>]", r);
        Assert.Empty(host.Warnings);
    }

    [Fact]
    public void UserCSharpPlugin_CanReadFileNextToScript()
    {
        var plugins = Path.Combine(_dir, "plugins");
        Directory.CreateDirectory(plugins);
        File.WriteAllText(Path.Combine(plugins, "greet.txt"), "こんにちは");
        File.WriteAllText(Path.Combine(plugins, "greet.csx"), "File.ReadAllText(Path.Combine(ScriptDir, \"greet.txt\")) + \"、\" + Arg");
        var (engine, host) = Create();
        var r = engine.Expand("<charuMACRO>$PLUG-IN<greet,世界>$PLUG-IN</charuMACRO>", Ctx());
        Assert.Equal("こんにちは、世界", r);
        Assert.Empty(host.Warnings);
    }

    [Theory]
    [InlineData("C:\\secret.txt")]
    [InlineData("\\\\server\\share\\x.dic")]
    [InlineData("/etc/passwd")]
    [InlineData("..\\x.dic")]
    [InlineData("plugin/../../x.dic")]
    public void FindFile_RejectsPathsOutsideSearchDirectories(string path)
    {
        Assert.False(PluginContext.IsSafeRelativePath(path));
    }

    [Theory]
    [InlineData("rep.dic")]
    [InlineData("plugin\\rep.dic")]
    [InlineData("sub/x.csx")]
    public void FindFile_AcceptsRelativePaths(string path)
    {
        Assert.True(PluginContext.IsSafeRelativePath(path));
    }

    [Fact]
    public void UserCSharpPlugin_PathInDataIsIgnored_OnlyPluginsFolderIsUsed()
    {
        var outside = Path.Combine(_dir, "outside");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "evil.csx"), "\"EVIL\"");
        var (engine, host) = Create();
        var r = engine.Expand($"<charuMACRO>[$PLUG-IN<{Path.Combine(outside, "evil.csx")},x>$PLUG-IN]</charuMACRO>", Ctx());
        Assert.Equal("[]", r);
        Assert.Single(host.Warnings);
    }

    [Fact]
    public void UnknownPlugin_Warns_AndRemovesTag()
    {
        var (engine, host) = Create();
        var r = engine.Expand("<charuMACRO>a$PLUG-IN<nothing.dll,x>$PLUG-INb</charuMACRO>", Ctx());
        Assert.Equal("ab", r);
        Assert.Single(host.Warnings);
    }
}
