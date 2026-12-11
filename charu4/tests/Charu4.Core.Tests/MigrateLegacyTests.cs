using Charu4.Core.Data;
using Charu4.Migrate;

namespace Charu4.Core.Tests;

/// <summary>移行ツールでの、Charu4 で削った機能の置き換えと警告。</summary>
public class MigrateLegacyTests
{
    private static FlatRecord Rec(string title, string data, string macro = "", DataKind kind = DataKind.Lock)
    {
        var t = new DateTime(2010, 1, 1);
        return new FlatRecord(1, -1, kind, IconKind.Default, title, data, macro, t, t);
    }

    [Theory]
    [InlineData("<charuMACRO>令和$WR年</charuMACRO>", "<charuMACRO>$WG$WY年</charuMACRO>")]
    [InlineData("<charuMACRO>R$WR</charuMACRO>", "<charuMACRO>R$WY</charuMACRO>")]
    [InlineData("no macro", "no macro")]
    public void WR_IsReplaced(string src, string expected)
    {
        Assert.Equal(expected, Legacy.UpgradeMacro(src));
    }

    [Fact]
    public void RemovedFeatures_AreWarned()
    {
        var warnings = new List<string>();
        var recs = Legacy.UpgradeRecords(new[]
        {
            Rec("平成", "<charuMACRO>$WH</charuMACRO>"),
            Rec("数える", "$PLUG-IN<.\\plugin\\countText.dll,$SEL>$PLUG-IN"),
            Rec("行", "$PLUG-IN<.\\plugin\\sline.dll,1,$SEL>$PLUG-IN"),
            Rec("16進", "$PLUG-IN<.\\plugin\\convText.dll,213,$SEL>$PLUG-IN"),
            Rec("全角", "<charuMACRO>$PLUG-IN<.\\plugin\\convText.dll,151,$SEL>$PLUG-IN</charuMACRO>"),
            Rec("履歴", "", "count=10\nnumber=yes", DataKind.History),
            Rec("ok", "plain"),
        }, warnings);
        Assert.Equal(7, recs.Count);
        Assert.Contains(warnings, w => w.StartsWith("「平成」") && w.Contains("$WH"));
        Assert.Contains(warnings, w => w.StartsWith("「数える」") && w.Contains("countText.csx"));
        Assert.Contains(warnings, w => w.StartsWith("「行」") && w.Contains("sline.csx"));
        Assert.Contains(warnings, w => w.StartsWith("「16進」") && w.Contains("213"));
        Assert.Contains(warnings, w => w.StartsWith("「履歴」") && w.Contains("number"));
        Assert.DoesNotContain(warnings, w => w.StartsWith("「全角」") || w.StartsWith("「ok」"));
    }
}
