using Charu4.Core.Data;
using Charu4.Core.Macro;

namespace Charu4.Core.Tests;

public sealed class ActiveContentScannerTests
{
    private static FlatRecord R(string data) => new(1, -1, DataKind.Lock, IconKind.Default, "t", data, "", DateTime.MinValue, DateTime.MinValue);

    [Fact]
    public void CountsExecutableMacros()
    {
        var r = ActiveContentScanner.Scan(new[]
        {
            R("plain text"),
            R("<charuMACRO>$Y/$M/$D</charuMACRO>"),
            R("<charuCS>1+1</charuCS>"),
            R("<charuMACRO>$SHELL<calc>$SHELL $RELATE<https://example.com>$RELATE</charuMACRO>"),
            R("<charuMACRO>$PLUG-IN<input,x>$PLUG-IN</charuMACRO>"),
        });
        Assert.Equal(new ActiveContentScanner.Result(1, 1, 1, 1), r);
        Assert.Contains("$SHELL", r.Describe());
    }

    [Fact]
    public void PlainDataHasNoActiveContent()
    {
        Assert.False(ActiveContentScanner.Scan(new[] { R("hello"), R("<charuMACRO>$SEL</charuMACRO>") }).Any);
    }
}
