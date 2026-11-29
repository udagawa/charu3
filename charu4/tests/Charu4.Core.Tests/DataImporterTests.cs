using Charu4.Core.Data;
using Charu4.Core.Storage;
using Charu4.Migrate;

namespace Charu4.Core.Tests;

public class DataImporterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4mig").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Migrate_C3dToDuckDb_ThenMerge()
    {
        var t = new DateTime(2010, 1, 1);
        var c3d = Path.Combine(_dir, "Charu3.c3d");
        File.WriteAllBytes(c3d, C3dReader.Write(new[]
        {
            new FlatRecord(5, -1, DataKind.Folder, IconKind.Default, "F", "", "", t, t),
            new FlatRecord(6, 5, DataKind.Lock, IconKind.Default, "a", "A", "", t, t),
            new FlatRecord(7, -1, DataKind.OneTime, IconKind.Default, "o", "O", "", t, t),
        }));
        var db = Path.Combine(_dir, "out.duckdb");
        var s = DataImporter.Migrate(C3dReader.Read(c3d), db, merge: false);
        Assert.Equal(3, s.Total);
        Assert.Equal(1, s.SkippedOneTime);

        var tree = new DuckDbDataStore(db).Load();
        Assert.Equal(new[] { "F" }, tree.Roots.Select(r => r.Title));

        DataImporter.Migrate(C3dReader.Read(c3d), db, merge: true);
        tree = new DuckDbDataStore(db).Load();
        Assert.Equal(new[] { "F", "F" }, tree.Roots.Select(r => r.Title));
        Assert.Equal(4, tree.All().Select(i => i.Id).Distinct().Count());
        Assert.All(tree.Roots, r => Assert.Equal("a", r.Children.Single().Title));
    }
}
