using Charu4.Core.Data;

namespace Charu4.Core.Tests;

public sealed class DataOptionValidatorTests
{
    [Fact]
    public void ValidHistoryFolderOptions_NoWarnings()
    {
        var w = DataOptionValidator.Validate("Count=20\r\nLock=no\r\nClassHistory=10\r\nHotKey=ctrl+shift+F1\r\nAfterKey=ctrl,s;1;100", OptionTarget.HistoryFolder);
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
    [InlineData("TitleLen=")]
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
}
