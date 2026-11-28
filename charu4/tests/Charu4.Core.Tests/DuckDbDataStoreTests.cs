using Charu4.Core.Data;
using Charu4.Core.Storage;

namespace Charu4.Core.Tests;

public class DuckDbDataStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "charu4test_" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private static DateTime T(int s) => new(2024, 1, 2, 3, 4, s);

    [Fact]
    public void SaveAndLoad_RoundTrip_KeepsOrderHierarchyAndSkipsOneTime()
    {
        var tree = DataTree.FromRecords(new[]
        {
            new FlatRecord(10, -1, DataKind.Folder | DataKind.FolderOpen, IconKind.Default, "F", "", "move=yes", T(1), T(2)),
            new FlatRecord(11, 10, DataKind.Lock, IconKind.Date, "b", "日本語\r\nテキスト", "", T(1), T(1)),
            new FlatRecord(12, 10, DataKind.Lock, IconKind.Default, "a", "x", "", T(1), T(1)),
            new FlatRecord(13, -1, DataKind.OneTime, IconKind.Default, "tmp", "tmp", "", T(1), T(1)),
            new FlatRecord(14, -1, DataKind.History, IconKind.Default, "H", "", "ClearRec=yes", T(1), T(1)),
            new FlatRecord(15, 14, DataKind.Lock, IconKind.Default, "h1", "h1", "", T(1), T(1)),
        });
        var store = new DuckDbDataStore(Path.Combine(_dir, "a.duckdb"));
        store.Save(tree);

        var loaded = store.Load();
        Assert.Equal(new[] { "F", "H" }, loaded.Roots.Select(r => r.Title));
        var f = loaded.Roots[0];
        Assert.True(f.IsOpen);
        Assert.Equal("move=yes", f.Macro);
        Assert.Equal(new[] { "b", "a" }, f.Children.Select(c => c.Title));
        Assert.Equal("日本語\r\nテキスト", f.Children[0].Data);
        Assert.Equal(IconKind.Date, f.Children[0].Icon);
        Assert.Equal(T(2), f.Updated);
        Assert.Empty(loaded.Roots[1].Children); // ClearRec
        Assert.Equal("1", store.GetMeta("schema_version"));
    }

    [Fact]
    public void Export_WritesSubtreeAsRoot()
    {
        var tree = DataTree.FromRecords(new[]
        {
            new FlatRecord(1, -1, DataKind.Folder, IconKind.Default, "A", "", "", T(1), T(1)),
            new FlatRecord(2, 1, DataKind.Folder, IconKind.Default, "B", "", "", T(1), T(1)),
            new FlatRecord(3, 2, DataKind.Lock, IconKind.Default, "c", "c", "", T(1), T(1)),
        });
        var store = new DuckDbDataStore(Path.Combine(_dir, "e.duckdb"));
        store.Export(tree.Roots[0].Children[0]);
        var t = store.Load();
        Assert.Single(t.Roots);
        Assert.Equal("B", t.Roots[0].Title);
        Assert.Equal("c", t.Roots[0].Children.Single().Title);
    }
}
