using Charu4.Core.Macro;
using Charu4.Scripting;

namespace Charu4.Core.Tests;

/// <summary>samples/plugins の C# プラグインのサンプルが動くこと。</summary>
public sealed class SamplePluginTests
{
    private sealed class NoActions : IScriptActions
    {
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

    private static readonly CSharpMacroRunner Runner = new(new NoActions());

    private static string SamplesDir()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null)
        {
            var cand = Path.Combine(d.FullName, "samples", "plugins");
            if (Directory.Exists(cand))
            {
                return cand;
            }
            d = d.Parent;
        }
        throw new DirectoryNotFoundException("samples/plugins が見つかりません");
    }

    private static string Run(string name, string arg, string sel = "")
    {
        var ctx = new MacroContext(sel, "", null, "", new DateTime(2026, 1, 2, 3, 4, 5));
        return Runner.RunFile(Path.Combine(SamplesDir(), name + ".csx"), arg, ctx);
    }

    [Fact]
    public void AllSamplesCompile()
    {
        var files = Directory.GetFiles(SamplesDir(), "*.csx");
        Assert.NotEmpty(files);
        foreach (var f in files)
        {
            Assert.Empty(Runner.Validate(File.ReadAllText(f)));
        }
    }

    [Theory]
    [InlineData("surround", "【,】,a,b", "", "【a,b】")]
    [InlineData("case", "upper,abc", "", "ABC")]
    [InlineData("case", "snake,HelloWorld fooBar", "", "hello_world_foo_bar")]
    [InlineData("case", "camel", "hello_big world", "helloBigWorld")]
    [InlineData("case", "pascal,hello world", "", "HelloWorld")]
    [InlineData("abbrev", "otsu. yoro", "", "お疲れさまです。. よろしくお願いいたします。")]
    [InlineData("dateadd", "7", "", "2026/01/09")]
    [InlineData("dateadd", "-1,M月d日(ddd)", "", "1月1日(木)")]
    [InlineData("numbering", ",a\r\nb\r\n", "", "1. a\r\n2. b")]
    [InlineData("numbering", "({0}) ,a\nb", "", "(1) a\r\n(2) b")]
    [InlineData("countText", "ab\r\nc", "", "5")]
    [InlineData("addQuotation", "> ,a\nb", "", "> a\n> b")]
    [InlineData("addQuotation", "noquote", "", "")]
    [InlineData("addBR", "a\r\nb", "", "a<br>\r\nb")]
    [InlineData("addBR", "a\nb", "", "a<br>\nb")]
    [InlineData("seline", "2,a\r\nb\r\nc", "", "b")]
    [InlineData("seline", "0,a\nb", "", "a")]
    [InlineData("seline", "5,a\nb", "", "")]
    [InlineData("seline", "x,a", "", "")]
    public void SampleResult(string name, string arg, string sel, string expected)
    {
        Assert.Equal(expected, Run(name, arg, sel));
    }

    [Fact]
    public void SampleArgumentError_IsReported()
    {
        var ex = Assert.Throws<MacroScriptException>(() => Run("surround", "x"));
        Assert.Contains("前,後,テキスト", ex.Message);
    }
}
