using Charu4.Core.Data;

namespace Charu4.Core.Tests;

public class DataTreeTests
{
    private static FlatRecord R(int id, int parent, DataKind k, string title) =>
        new(id, parent, k, IconKind.Default, title, title, "", DateTime.MinValue, DateTime.MinValue);

    [Fact]
    public void FromRecords_DuplicateIdsAreRenumbered_AndOrphansGoToRoot()
    {
        var t = DataTree.FromRecords(new[]
        {
            R(1, -1, DataKind.Folder, "F"),
            R(1, -1, DataKind.Lock, "dup"),
            R(2, 99, DataKind.Lock, "orphan"),
            R(3, 1, DataKind.Lock, "child"),
        });
        Assert.Equal(new[] { "F", "dup", "orphan" }, t.Roots.Select(r => r.Title));
        Assert.Equal("child", t.Roots[0].Children.Single().Title);
        Assert.Equal(4, t.All().Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public void DataOptions_Parse()
    {
        var m = "Count=10\r\nLock=yes\r\nmacro=Charu3Data1.0\r\nTitleLen=";
        Assert.Equal(10, DataOptions.GetInt(m, "count"));
        Assert.Equal(1, DataOptions.GetInt(m, "lock"));
        Assert.Equal(-1, DataOptions.GetInt(m, "number"));
        Assert.Equal(-1, DataOptions.GetInt(m, "titlelen"));
        Assert.Equal("Charu3Data1.0", DataOptions.GetString(m, "MACRO"));
        var m2 = DataOptions.Set(m, "number", "yes");
        Assert.Equal(1, DataOptions.GetInt(m2, "Number"));
        Assert.Equal(-1, DataOptions.GetInt(DataOptions.Set(m2, "count", null), "count"));
    }
}
