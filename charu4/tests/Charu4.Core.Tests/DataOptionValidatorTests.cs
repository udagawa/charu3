using Charu4.Core.Data;

namespace Charu4.Core.Tests;

public sealed class DataOptionValidatorTests
{
    [Fact]
    public void ValidHistoryFolderOptions_NoWarnings()
    {
        var w = DataOptionValidator.Validate("Count=20\r\nLock=no\r\nHotKey=ctrl+shift+F1\r\nAfterKey=ctrl,s;1;100", OptionTarget.HistoryFolder);
        Assert.Empty(w);
    }

    [Fact]
    public void UnknownKey_SuggestsClosest()
    {
        var w = Assert.Single(DataOptionValidator.Validate("Cuont=20", OptionTarget.HistoryFolder));
        Assert.Contains("Count", w);
        Assert.StartsWith("1 行目", w);
    }

    [Fact]
    public void HistoryOnlyKeyOnData_Warns()
    {
        Assert.Contains("履歴フォルダでのみ", Assert.Single(DataOptionValidator.Validate("Count=5", OptionTarget.Data)));
    }

    [Theory]
    [InlineData("Count=abc")]
    [InlineData("Move=maybe")]
    [InlineData("HotKey=ctrl+")]
    [InlineData("BeforKey=ctrl,nosuchkey")]
    [InlineData("TitleLen=10")]
    [InlineData("HotKey=alt*2")]
    [InlineData("just text")]
    public void BadValues_Warn(string macro)
    {
        Assert.NotEmpty(DataOptionValidator.Validate(macro, OptionTarget.HistoryFolder));
    }

    [Fact]
    public void BeforeKey_CorrectSpellingIsAccepted_AndRead()
    {
        Assert.Empty(DataOptionValidator.Validate("BeforeKey=ctrl,a", OptionTarget.Data));
        Assert.Equal("ctrl,a", DataOptions.GetString("BeforeKey=ctrl,a", DataOptions.BeforeKey));
    }

    [Theory]
    [InlineData("Number=yes")]
    [InlineData("TitleLen=10")]
    [InlineData("ClassHistory=5")]
    [InlineData("DuplicationCheck=yes")]
    [InlineData("HotKey=alt*2")]
    public void RemovedOptions_Warn(string macro)
    {
        Assert.Contains("廃止", Assert.Single(DataOptionValidator.Validate(macro, OptionTarget.HistoryFolder)));
    }
}
