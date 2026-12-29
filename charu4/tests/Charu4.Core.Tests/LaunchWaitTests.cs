using System.Diagnostics;
using Charu4.Core.Data;
using Charu4.Core.Macro;

namespace Charu4.Core.Tests;

/// <summary>$SHELL で起動したアプリが前面に来る場合 (B3)。</summary>
public class LaunchWaitTests
{
    [Fact]
    public void StopsWhenInputIdle()
    {
        int calls = 0;
        LaunchWait.Wait(_ => ++calls == 3, () => false, 10000);
        Assert.Equal(3, calls);
    }

    /// <summary>Windows 11 の notepad.exe: 入力待ちにならないが、別のプロセスのウィンドウが前面に来る。</summary>
    [Fact]
    public void StopsWhenForegroundChanges()
    {
        int calls = 0;
        LaunchWait.Wait(_ => { calls++; return false; }, () => calls == 2, 10000);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void StopsAtTimeout()
    {
        int waited = 0;
        LaunchWait.Wait(ms => { waited += ms; return false; }, () => false, 1000);
        Assert.Equal(1000, waited);
    }

    /// <summary>画面のないプログラムは Process.WaitForInputIdle が例外になるが、起動はできているので失敗にしない。</summary>
    [Fact]
    public void ConsoleProgram_IsNotAnError()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        using var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit") { CreateNoWindow = true })!;
        LaunchWait.Wait(p.WaitForInputIdle, () => false, 1000);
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

    [Theory]
    [InlineData("<charuMACRO>$SHELL<notepad.exe>$SHELL</charuMACRO>", "", false)]
    [InlineData("<charuMACRO>$RELATE<https://example.com>$RELATE</charuMACRO>", "", false)]
    [InlineData("<charuMACRO>$SHELL<notepad.exe>$SHELL</charuMACRO>abc", "", true)]
    [InlineData("<charuMACRO>$SHELL<notepad.exe>$SHELL</charuMACRO><charuMACRO_KEY>enter</charuMACRO_KEY>", "", true)]
    [InlineData("<charuMACRO>$SHELL<notepad.exe>$SHELL</charuMACRO>", "BeforKey=enter", true)]
    [InlineData("<charuMACRO>$SHELL<notepad.exe>$SHELL</charuMACRO>", "AfterKey=enter", true)]
    public void HasOutput(string data, string option, bool expected)
    {
        var item = new DataItem { Data = data, Macro = option };
        var text = new MacroEngine(new Host()).ExpandMarked(data, new MacroContext("", "", item, "", DateTime.Now));
        Assert.Equal(expected, MacroEngine.HasOutput(text, item));
    }
}
