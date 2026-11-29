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
        foreach (var name in new[] { "input", "repDic", "convText", "seline", "sline", "URLencode", "countText", "addQuotation", "addBR", "test", "postMsg", "HostGet" })
        {
            Assert.NotNull(PluginRegistry.FindMacro($".\\plugin\\{name}.dll"));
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
        var asset = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "src", "Charu4.App", "Assets", "plugin", "rep.dic"));
        if (!File.Exists(asset))
        {
            return;
        }
        var list = RepDicPlugin.ParseDictionary(File.ReadAllText(asset));
        Assert.Contains(("１", "1"), list);
    }

    [Fact]
    public void Seline_PicksLine()
    {
        var p = new SelinePlugin();
        Assert.Equal("b", Run(p, "2,a\r\nb\r\nc"));
        Assert.Equal("a", Run(p, "0,a\nb"));
        Assert.Equal("", Run(p, "5,a\nb"));
        Assert.Equal("", Run(p, "x,a"));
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
    public void SimplePlugins()
    {
        Assert.Equal("5", Run(new CountTextPlugin(), "ab\r\nc"));
        Assert.Equal("> a\n> b", Run(new AddQuotationPlugin(), "> ,a\nb"));
        Assert.Equal("", Run(new AddQuotationPlugin(), "noquote"));
        Assert.Equal("a<br>\r\nb", Run(new AddBrPlugin(), "a\r\nb"));
        Assert.Equal("a<br>\nb", Run(new AddBrPlugin(), "a\nb"));
        Assert.Equal(TestPlugin.Result, Run(new TestPlugin(), "anything"));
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
    public void HostGet_InvalidAddress_NotFound()
    {
        Assert.Equal(HostGetPlugin.NotFound, Run(new HostGetPlugin(), "not an address"));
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
    public void ConvText_KanjiCodes_RoundTrip()
    {
        var jis = Conv(122, "aあｱb");
        Assert.Equal("a\x1b$B$\"\x1b(I1\x1b(Bb", jis);
        Assert.Equal("aあｱb", Conv(127, jis));
        // EUC のバイト列は cp932 の文字列として保持する (旧版と同じ)。cp932 で表せるバイト並びなら往復できる
        var euc = Conv(121, "あい");
        Assert.Equal("､｢､､", euc);
        Assert.Equal("あい", Conv(124, euc));
        Assert.Equal("あい", Conv(127, Conv(125, euc)));
        Assert.Equal("あい", Conv(124, Conv(128, Conv(122, "あい"))));
        Assert.Equal("\a$\"\ba", Conv(123, "あa"));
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
    public void ConvText_LinesAndCode()
    {
        Assert.Equal("a\r\nb", Conv(211, "a\r\n  \t\r\n\r\nb"));
        Assert.Equal("Aあ", Conv(212, "41 82 a0"));
        Assert.Equal("00000000* 41 42" + new string(' ', 18) + " -" + new string(' ', 24) + " *AB" + new string(' ', 14) + "*\n", Conv(213, "AB"));
        Assert.Equal("mov a \nb\n", Conv(221, "mov a ;c\n ; only\n\nb"));
        Assert.Equal("a \nb\n \"/*x*/\"", Conv(231, "a // c\nb/* x\n*/ \"/*x*/\""));
        Assert.Equal("x /* c*/\r\n", Conv(232, "x // c\r\n"));
    }

    [Fact]
    public void ConvText_Html()
    {
        Assert.Equal("<A HREF=\"x.html\">a</A><!-- b -->", Conv(311, "<a href=\"x.html\">a</a><!-- b -->"));
        Assert.Equal("<p class=Q>", Conv(312, "<P CLASS=Q>"));
        Assert.Equal("&lt;a&gt; &amp; \"", Conv(313, "<a> & \""));
        Assert.Equal("&lt;a&nbsp;b=&quot;c&quot;&gt;", Conv(315, "<a b=\"c\">"));
        Assert.Equal("a<b\r\n", Conv(321, "<p>a&lt;b</p>\r\n<p></p>\r\n"));
        Assert.Equal("a\r\nb", Conv(322, "a<br>b"));
        Assert.Contains("<pre>\r\n&lt;x&gt;\r\n</pre>", Conv(325, "<x>\r\n"));
        Assert.Contains("<tr><td>a<td>b</tr>\r\n", Conv(332, "a,b\r\n"));
        Assert.Equal("a,b\r\nc,d\r\n", Conv(331, "<table><tr><td>a</td><td>b</td></tr>\n<tr><td>c</td><td>d</td></tr></table>"));
        Assert.Equal("a\tb\r\n", Conv(333, "<table><tr><th>a<th>b</table>"));
        Assert.Equal("ab", Conv(341, "a<!-- x -->b"));
        Assert.Equal("<p>ab</p>", Conv(342, "<p style=\"color:red\">a<span>x</span><ruby>b</ruby></p>"));
        Assert.Equal("x.html\r\ny.png\r\n", Conv(355, "<a href=\"x.html\">t</a><img src='y.png'>"));
        Assert.Equal("y.png\r\n", Conv(356, "<img src=z.cgi><img src=y.png>"));
        Assert.Contains("<tr><td><a href=\"x\">x</a>\r\n", Conv(351, "<A HREF=x>t</A>"));
    }

    [Fact]
    public void ConvText_Encodings()
    {
        Assert.Equal("gqA=", Conv(416, "あ"));
        Assert.Equal("あ", Conv(414, "gqA="));
        Assert.Equal("8J+YgA==", Conv(416, "😀"));
        Assert.Equal("Subject: テスト", Conv(413, "Subject: =?ISO-2022-JP?B?GyRCJUYlOSVIGyhC?="));
        Assert.Equal("a=b\r\nc", Conv(412, "a=3Db=\r\n\r\nc"));
        Assert.Equal("Cat", Conv(411, "begin 644 cat.txt\n#0V%T\n`\nend\n"));
    }
}
