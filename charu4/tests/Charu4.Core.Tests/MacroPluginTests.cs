using System.Text;
using Charu4.Core.Data;
using Charu4.Core.Plugins;
using Charu4.Core.Plugins.Macro;

namespace Charu4.Core.Tests;

public class MacroPluginTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4macro").FullName;

    public MacroPluginTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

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

    private sealed class FakeHost : IPluginHost
    {
        public List<string> Warnings { get; } = new();
        public List<(bool Post, bool ToFocus, uint Msg, nuint WParam, nint LParam)> Messages { get; } = new();
        public string? InputResult { get; set; } = "入力値";
        public string? LastInputTitle { get; private set; }

        public string? InputBox(string title, string defaultText)
        {
            LastInputTitle = title;
            return InputResult;
        }

        public void SendMessageToTarget(bool post, bool toFocus, uint msg, nuint wParam, nint lParam)
        {
            Messages.Add((post, toFocus, msg, wParam, lParam));
        }

        public void Warn(string message)
        {
            Warnings.Add(message);
        }
    }

    private PluginContext Ctx(FakeHost host) => new(new DataItem { Title = "t" }, "", "", "", host, new[] { _dir });

    private string Run(IMacroPlugin plugin, string arg, FakeHost? host = null) => plugin.Invoke(arg, Ctx(host ?? new FakeHost()));

    private static string Conv(int type, string text) => new ConvTextPlugin().Invoke($"{type},{text}", new PluginContext(null, "", "", "", new FakeHost(), Array.Empty<string>()));

    [Fact]
    public void AllPlugins_AreDiscoveredByRegistry()
    {
        foreach (var name in new[] { "input", "repDic", "convText", "URLencode", "postMsg" })
        {
            Assert.NotNull(PluginRegistry.FindMacro($".\\plugin\\{name}.dll"));
        }
        // 単純なものは組み込みから外し、サンプルの .csx にした
        foreach (var name in new[] { "seline", "sline", "countText", "addQuotation", "addBR" })
        {
            Assert.Null(PluginRegistry.FindMacro($".\\plugin\\{name}.dll"));
        }
    }

    [Fact]
    public void Input_UsesTitle_AndCancelIsEmpty()
    {
        var host = new FakeHost();
        Assert.Equal("入力値", Run(new InputPlugin(), "タイトル", host));
        Assert.Equal("タイトル", host.LastInputTitle);
        host.InputResult = null;
        Assert.Equal("", Run(new InputPlugin(), "x", host));
    }

    [Fact]
    public void RepDic_ReplacesWithDictionary_Utf8AndCp932()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "plugin"));
        File.WriteAllText(Path.Combine(_dir, "plugin", "rep.dic"), "ａ\tA\nｂ\tB\\nC\n\tignored\nx\n");
        Assert.Equal("AB\nCc", Run(new RepDicPlugin(), ".\\plugin\\rep.dic,ａｂc"));

        File.WriteAllBytes(Path.Combine(_dir, "sj.dic"), Encoding.GetEncoding(932).GetBytes("全角\t半角\r\n"));
        Assert.Equal("半角です", Run(new RepDicPlugin(), "sj.dic,全角です"));

        var host = new FakeHost();
        Assert.Equal("", Run(new RepDicPlugin(), "none.dic,abc", host));
        Assert.Single(host.Warnings);
        Assert.Equal("", Run(new RepDicPlugin(), "nocomma"));
    }

    [Fact]
    public void RepDic_BundledDictionary_Works()
    {
        var list = RepDicPlugin.ParseDictionary(RepDicPlugin.BundledDictionary());
        Assert.Contains(("１", "1"), list);

        // ファイルが無ければ内蔵の rep.dic を使う (旧形式のパスでも)。絶対パスは内蔵にしない
        Assert.Equal("123", Run(new RepDicPlugin(), "rep.dic,１２３"));
        Assert.Equal("123", Run(new RepDicPlugin(), ".\\plugin\\rep.dic,１２３"));
        var host = new FakeHost();
        Assert.Equal("", Run(new RepDicPlugin(), "C:\\x\\rep.dic,１２３", host));
        Assert.Single(host.Warnings);

        // 同じ名前のファイルを置けばそちらを使う
        Directory.CreateDirectory(Path.Combine(_dir, "plugin"));
        File.WriteAllText(Path.Combine(_dir, "plugin", "rep.dic"), "１\tone\n");
        Assert.Equal("one２", Run(new RepDicPlugin(), "rep.dic,１２"));
    }

    [Fact]
    public void UrlEncode_AllBytesLowerHex_WithCharset()
    {
        var p = new UrlEncodePlugin();
        Assert.Equal("%41%20%e3%81%82", Run(p, "A あ"));
        Assert.Equal("%41%20%82%a0", Run(p, "charset=shift_jis,A あ"));
        Assert.Equal("%a4%a2", Run(p, "charset=euc-jp,あ"));
        Assert.Equal("%e3%81%82", Run(p, "charset=utf-8,あ"));
    }

    [Fact]
    public void PostMsg_SendsToHost()
    {
        var host = new FakeHost();
        Assert.Equal("", Run(new PostMsgPlugin(), "p,a,10,0,ffffffff", host));
        Assert.Equal("", Run(new PostMsgPlugin(), "s,c,0x111,1A,0", host));
        Assert.Equal("", Run(new PostMsgPlugin(), "x,c,1,1,1", host));
        Assert.Equal("", Run(new PostMsgPlugin(), "p,a,zz,0,0", host));
        Assert.Equal(2, host.Messages.Count);
        Assert.Equal((true, false, 0x10u, (nuint)0, (nint)(-1)), host.Messages[0]);
        Assert.Equal((false, true, 0x111u, (nuint)0x1A, (nint)0), host.Messages[1]);
    }

    [Fact]
    public void ConvText_InvalidType_WarnsAndEmpty()
    {
        var host = new FakeHost();
        Assert.Equal("", Run(new ConvTextPlugin(), "999,abc", host));
        Assert.Equal("", Run(new ConvTextPlugin(), "117,abc", host));
        Assert.Equal(2, host.Warnings.Count);
        Assert.Equal("", Run(new ConvTextPlugin(), "151, ", host));
        Assert.Equal("", Run(new ConvTextPlugin(), "abc", host));
    }

    [Fact]
    public void ConvText_Newlines()
    {
        Assert.Equal("a\nb\rc", Conv(111, "a\r\nb\rc"));
        Assert.Equal("a\rb", Conv(112, "a\r\nb"));
        Assert.Equal("a\r\nb", Conv(113, "a\nb"));
        Assert.Equal("a\rb", Conv(114, "a\nb"));
        Assert.Equal("a\r\nb", Conv(115, "a\rb"));
        Assert.Equal("a\nb", Conv(116, "a\rb"));
    }

    [Fact]
    public void ConvText_KanaAndCase()
    {
        Assert.Equal("ＡＢｃ　１！ガパア。", Conv(151, "ABc 1!ｶﾞﾊﾟｱ｡"));
        Assert.Equal("ABc 1!ｶﾞﾊﾟｱｶﾞ漢", Conv(152, "ＡＢｃ　１！ガパアが漢"));
        Assert.Equal("ABガ", Conv(153, "ABｶﾞ"));
        Assert.Equal("ＡＢｶﾞｱ", Conv(154, "ＡＢガあ"));
        Assert.Equal("カタカナガ漢", Conv(155, "かたかなが漢"));
        Assert.Equal("ひらがなぽ", Conv(156, "ヒラガナポ"));
        Assert.Equal("abcＡ", Conv(141, "ABcＡ"));
        Assert.Equal("ABCａ", Conv(142, "abCａ"));
    }

    [Fact]
    public void ConvText_RemovedTypes_Warn()
    {
        foreach (var type in new[] { 121, 122, 128, 143, 161, 415, 212, 213, 221, 231, 232, 311, 321, 326, 331, 341, 351, 356, 411, 412, 413 })
        {
            var host = new FakeHost();
            Assert.Equal("", Run(new ConvTextPlugin(), $"{type},あい", host));
            Assert.Contains("廃止", Assert.Single(host.Warnings));
        }
    }

    [Fact]
    public void ConvText_Tabs()
    {
        Assert.Equal("a\tb\n", Conv(172, "a   b\n"));
        Assert.Equal("a b", Conv(172, "a b"));
        Assert.Equal("a   b", Conv(175, "a\tb"));
        Assert.Equal("あ  b", Conv(175, "あ\tb"));
    }

    [Fact]
    public void ConvText_RemoveBlankLines()
    {
        Assert.Equal("a\r\nb", Conv(211, "a\r\n  \t\r\n\r\nb"));
    }

    [Fact]
    public void ConvText_Encodings()
    {
        Assert.Equal("gqA=", Conv(416, "あ"));
        Assert.Equal("あ", Conv(414, "gqA="));
        Assert.Equal("8J+YgA==", Conv(416, "😀"));
    }
}
