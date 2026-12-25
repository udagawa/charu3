using Charu4.Core.Macro;
using Charu4.Core.Settings;

namespace Charu4.Core.Tests;

public class MacroEngineTests
{
    private sealed class Host : IMacroHost
    {
        public List<string> Log { get; } = new();
        public void ShellOpen(string target) => Log.Add("open:" + target);
        public void RunCommand(string commandLine) => Log.Add("run:" + commandLine);
        public void Warn(string message) => Log.Add("warn");
    }

    private static readonly DateTime Now = new(2025, 3, 8, 21, 5, 9); // 土曜

    private static string X(string data, string sel = "", string clip = "", Host? host = null) =>
        new MacroEngine(host ?? new Host()).Expand(data, new MacroContext(sel, clip, null, "", Now));

    [Theory]
    [InlineData("<charuMACRO>$Y/$M/$D</charuMACRO>", "2025/03/08")]
    [InlineData("<charu2MACRO>$y</charu2MACRO>", "25")]
    [InlineData("<charuMACRO>$WG$WY年</charuMACRO>", "令和07年")]
    [InlineData("<charuMACRO>$MM $ddd $dd $d曜日</charuMACRO>", "Mar Saturday Sat 土曜日")]
    [InlineData("<charuMACRO>$H:$m:$s $AMPM $h $ampm</charuMACRO>", "21:05:09 PM 09 午後")]
    [InlineData("$Y outside <charuMACRO>$Y</charuMACRO>", "$Y outside 2025")]
    [InlineData("no tags", "no tags")]
    public void DateMacros(string src, string expected) => Assert.Equal(expected, X(src));

    [Theory]
    [InlineData(2019, 4, 30, "平成", 31)]
    [InlineData(2019, 5, 1, "令和", 1)]
    [InlineData(1989, 1, 7, "昭和", 64)]
    [InlineData(1989, 1, 8, "平成", 1)]
    public void JapaneseEra_FollowsEraChange(int y, int m, int d, string name, int year)
    {
        var t = new DateTime(y, m, d);
        Assert.Equal(name, JapaneseEra.Name(t));
        Assert.Equal(year, JapaneseEra.Year(t));
    }

    [Fact]
    public void Sel_And_Clip_AreNotReinterpreted()
    {
        var r = X("<charuMACRO>[$SEL][$CLIP]</charuMACRO>", sel: "a<charuMACRO>$Y</charuMACRO>$CLIP", clip: "c");
        Assert.Equal("[a<charuMACRO>$Y</charuMACRO>$CLIP][c]", r);
    }

    [Fact]
    public void Shell_Relate_Plugin()
    {
        var h = new Host();
        var r = X("<charuMACRO>A$SHELL<notepad.exe x>$SHELLB$RELATE<C:\\a.txt>$RELATEC$PLUG-IN<nothing.dll,y>$PLUG-IND</charuMACRO>", host: h);
        Assert.Equal("ABCD", r);
        Assert.Equal(new[] { "warn", "open:C:\\a.txt", "run:notepad.exe x" }, h.Log);
    }

    private sealed class Runner : ICSharpMacroRunner
    {
        public List<string> Codes { get; } = new();
        public string Result { get; set; } = "R";
        public string Run(string code, MacroContext context)
        {
            Codes.Add(code);
            return Result;
        }
    }

    [Fact]
    public void Sel_Clip_CSharpAndShellTags_AreNotExecuted()
    {
        var h = new Host();
        var runner = new Runner();
        var e = new MacroEngine(h) { CSharpRunner = runner };
        var sel = "<charuCS>1+1</charuCS>$SHELL<calc.exe>$SHELL$RELATE<x>$RELATE";
        var r = e.Expand("<charuMACRO>$SEL|$CLIP</charuMACRO>", new MacroContext(sel, "<charuCS>2</charuCS>", null, "", Now));
        Assert.Equal(sel + "|<charuCS>2</charuCS>", r);
        Assert.Empty(runner.Codes);
        Assert.Empty(h.Log);
    }

    [Fact]
    public void KeyMacrosFromSelOrCSharp_AreNotSplit()
    {
        var runner = new Runner { Result = "<charuMACRO_KEY>enter</charuMACRO_KEY>" };
        var e = new MacroEngine(new Host()) { CSharpRunner = runner };
        var raw = e.ExpandMarked("<charuMACRO>$SEL</charuMACRO><charuCS>x</charuCS><charuMACRO_KEY>tab</charuMACRO_KEY>",
            new MacroContext("a<charuMACRO_KEY>ctrl,a</charuMACRO_KEY>", "", null, "", Now));
        var segs = MacroEngine.SplitKeyMacros(raw);
        Assert.Equal(new[] { new PasteSegment("a<charuMACRO_KEY>ctrl,a</charuMACRO_KEY><charuMACRO_KEY>enter</charuMACRO_KEY>", "tab") }, segs);
        Assert.Equal(new[] { "x" }, runner.Codes);
    }

    [Fact]
    public void MacroNameNo_DoesNotSplitKeyMacros()
    {
        var raw = new MacroEngine(new Host()).ExpandMarked("a<charuMACRO_KEY>enter</charuMACRO_KEY>$SEL",
            new MacroContext("s", "", null, "", Now), "no");
        Assert.Equal(new[] { new PasteSegment("a<charuMACRO_KEY>enter</charuMACRO_KEY>$SEL", null) }, MacroEngine.SplitKeyMacros(raw));
    }

    [Theory]
    [InlineData(0, "12 午前")]
    [InlineData(11, "11 午前")]
    [InlineData(12, "12 午後")]
    [InlineData(13, "01 午後")]
    public void TwelveHourClock(int hour, string expected) =>
        Assert.Equal(expected, new MacroEngine(new Host()).Expand("<charuMACRO>$h $ampm</charuMACRO>",
            new MacroContext("", "", null, "", new DateTime(2025, 1, 1, hour, 0, 0))));

    [Fact]
    public void MacroNameNo_DisablesExpansion() =>
        Assert.Equal("<charuMACRO>$Y</charuMACRO>",
            new MacroEngine(new Host()).Expand("<charuMACRO>$Y</charuMACRO>", new MacroContext("", "", null, "", Now), "no"));

    [Theory]
    [InlineData("x\uE000y", null)]
    [InlineData("x\uE000y", "no")]
    [InlineData("<charuMACRO>$SEL</charuMACRO>", null)]
    [InlineData("<charuMACRO>$CLIP</charuMACRO>", null)]
    public void PrivateUseCharacters_AreKept(string data, string? macroName)
    {
        // U+E000 は外字の先頭
        var raw = new MacroEngine(new Host()).ExpandMarked(data, new MacroContext("x\uE000y", "x\uE000y", null, "", Now), macroName);
        Assert.Equal(new[] { new PasteSegment("x\uE000y", null) }, MacroEngine.SplitKeyMacros(raw));
    }

    [Fact]
    public void SplitKeyMacros()
    {
        var segs = MacroEngine.SplitKeyMacros("abc<charuMACRO_KEY>enter</charuMACRO_KEY>def<charu2MACRO_KEY>tab;2;100</charu2MACRO_KEY>");
        Assert.Equal(new[] { new PasteSegment("abc", "enter"), new PasteSegment("def", "tab;2;100") }, segs);
        Assert.Equal(new[] { new PasteSegment("plain", null) }, MacroEngine.SplitKeyMacros("plain"));
    }

    [Fact]
    public void KeyMacroAndHotKeyParsing()
    {
        var k = KeyMacro.Parse("ctrl,a;3;20000");
        Assert.Equal(new[] { 0x11, 'A' }, k.Keys);
        Assert.Equal(3, k.Count);
        Assert.Equal(10000, k.SleepMs);
        Assert.Equal(1, KeyMacro.Parse("enter").Count);

        Assert.Equal(new HotKeySpec(HotKeyModifiers.Control | HotKeyModifiers.Shift, 0x70), HotKeySpec.Parse("ctrl+shift+F1"));
        Assert.Equal(0, HotKeySpec.Parse("alt*2").Vk); // 修飾キー 2 度押しは廃止
        Assert.Equal(new HotKeySpec(HotKeyModifiers.Alt, 0x41), HotKeySpec.Parse("Alt+0x41"));
        Assert.Equal("Ctrl+Shift+F1", HotKeySpec.Parse("ctrl+shift+F1").ToString());
    }
}
