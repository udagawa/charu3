using Charu4.Core.Data;

namespace Charu4.Core.Tests;

public sealed class FuzzyFilterTests
{
    [Theory]
    [InlineData("abc", "xxabcxx")]
    [InlineData("abc", "a_b_c")]
    [InlineData("ABC", "abc")]
    [InlineData("ｱｲｳ", "アイウ")]
    [InlineData("あいう", "アイウ")]
    [InlineData("ｔｅｓｔ", "Test")]
    public void Matches(string q, string text)
    {
        Assert.NotNull(FuzzyMatch.Score(FuzzyMatch.Normalize(q), text));
    }

    [Theory]
    [InlineData("abc", "acb")]
    [InlineData("xyz", "abc")]
    public void DoesNotMatch(string q, string text)
    {
        Assert.Null(FuzzyMatch.Score(FuzzyMatch.Normalize(q), text));
    }

    [Fact]
    public void SubstringAndPrefixRankHigher()
    {
        var q = FuzzyMatch.Normalize("mail");
        int prefix = FuzzyMatch.Score(q, "mail address")!.Value;
        int middle = FuzzyMatch.Score(q, "my mail")!.Value;
        int scattered = FuzzyMatch.Score(q, "m-a-i-l")!.Value;
        Assert.True(prefix > middle);
        Assert.True(middle > scattered);
    }

    [Fact]
    public void Filter_TitleBeforeData_DataItemsOnly()
    {
        var t = new DataTree();
        var f = t.Add(new DataItem { Kind = DataKind.Folder, Title = "mail folder" });
        var a = t.Add(new DataItem { Kind = DataKind.Lock, Title = "署名", Data = "mail: x@example.com" }, f, asChild: true);
        var b = t.Add(new DataItem { Kind = DataKind.Lock, Title = "mail 定型文", Data = "本文" });
        t.Add(new DataItem { Kind = DataKind.Lock, Title = "関係ない", Data = "zzz" });
        var r = t.Filter("mail");
        Assert.Equal(new[] { b, a }, r);
    }

    [Fact]
    public void Filter_EmptyQuery_ReturnsNothing()
    {
        var t = new DataTree();
        t.Add(new DataItem { Kind = DataKind.Lock, Title = "a", Data = "a" });
        Assert.Empty(t.Filter("  "));
    }
}
