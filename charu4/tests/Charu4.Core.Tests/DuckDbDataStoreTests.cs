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
        Assert.Equal(DuckDbDataStore.SchemaVersion.ToString(), store.GetMeta("schema_version"));
    }

    private static FlatRecord Rec(int id, string title, int parent = -1, byte[]? image = null) =>
        new(id, parent, DataKind.Lock, image is null ? IconKind.Default : IconKind.Image, title, title, "", T(1), T(1), image);

    private void AssertStored(string path, List<FlatRecord> expected)
    {
        var actual = new DuckDbDataStore(path).LoadRecords();
        Assert.Equal(expected.Select(x => x.Id), actual.Select(x => x.Id));
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.True(DuckDbDataStore.SameContent(expected[i], actual[i]), $"id {expected[i].Id}");
        }
    }

    [Fact]
    public void DiffSave_DeleteUpdateReorderInsert()
    {
        var path = Path.Combine(_dir, "diff.duckdb");
        var store = new DuckDbDataStore(path);
        var v1 = new List<FlatRecord> { Rec(1, "a"), Rec(2, "b"), Rec(3, "c", image: new byte[] { 1, 2 }), Rec(4, "d"), Rec(5, "e", 4) };
        store.SaveRecords(v1);
        AssertStored(path, v1);

        // 先頭に追加 (並びがずれる)、削除、タイトル変更、画像変更、親の変更
        var v2 = new List<FlatRecord>
        {
            Rec(6, "new", image: new byte[] { 9 }), Rec(1, "a"), Rec(3, "c", image: new byte[] { 1, 3 }),
            Rec(4, "d2"), Rec(5, "e", 1),
        };
        store.SaveRecords(v2);
        AssertStored(path, v2);

        // 読み込んだ直後からも差分保存できる
        var store2 = new DuckDbDataStore(path);
        store2.LoadRecords();
        var v3 = new List<FlatRecord> { Rec(1, "a"), Rec(6, "new", image: new byte[] { 9 }), Rec(4, "d2") };
        store2.SaveRecords(v3);
        AssertStored(path, v3);
    }

    [Fact]
    public void DiffSave_NoChange_DoesNotWrite()
    {
        var path = Path.Combine(_dir, "nochange.duckdb");
        var store = new DuckDbDataStore(path);
        var v1 = new List<FlatRecord> { Rec(1, "a"), Rec(2, "b") };
        store.SaveRecords(v1);
        var savedAt = store.GetMeta("saved_at");
        Thread.Sleep(20);
        store.SaveRecords(new List<FlatRecord> { Rec(1, "a"), Rec(2, "b") });
        Assert.Equal(savedAt, store.GetMeta("saved_at"));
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

    [Fact]
    public void Image_RoundTrip()
    {
        var t = new DataTree();
        var h = t.Add(new DataItem { Kind = DataKind.History, Title = "履歴", Macro = "count=10\nlock=yes" });
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };
        t.AddImageToHistoryFolders(png, "[画像] 1×1");
        var store = new DuckDbDataStore(Path.Combine(_dir, "img.duckdb"));
        store.Save(t);
        var loaded = store.Load();
        var img = Assert.Single(loaded.All(), i => i.IsImage);
        Assert.Equal(png, img.Image);
        Assert.Equal(IconKind.Image, img.Icon);
        Assert.Equal("[画像] 1×1", img.Title);
        Assert.Null(loaded.All().First(i => i.IsHistoryFolder).Image);
    }

    [Fact]
    public void OldSchemaWithoutImageColumn_IsUpgraded()
    {
        var path = Path.Combine(_dir, "v1.duckdb");
        Directory.CreateDirectory(_dir);
        using (var con = new DuckDB.NET.Data.DuckDBConnection($"Data Source={path}"))
        {
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE items (id INTEGER PRIMARY KEY, parent_id INTEGER NOT NULL, sort_order INTEGER NOT NULL,
                  kind UTINYINT NOT NULL, icon TINYINT NOT NULL, title VARCHAR NOT NULL, data VARCHAR NOT NULL,
                  macro VARCHAR NOT NULL, created_at TIMESTAMP, updated_at TIMESTAMP);
                """;
            cmd.ExecuteNonQuery();
            cmd.CommandText = "INSERT INTO items VALUES (1, -1, 0, 2, 0, 't', 'd', '', NULL, NULL);";
            cmd.ExecuteNonQuery();
        }
        var store = new DuckDbDataStore(path);
        var t = store.Load();
        Assert.Equal("d", Assert.Single(t.All()).Data);
        store.Save(t);
        Assert.Single(store.Load().All());
    }

    [Theory]
    [InlineData("ALTER TABLE items ADD COLUMN tag VARCHAR")]
    [InlineData("ALTER TABLE items RENAME COLUMN data TO body")]
    public void NewerSchema_IsRejectedWithoutWriting(string change)
    {
        var path = Path.Combine(_dir, "newer.duckdb");
        var t = new DataTree();
        t.Add(new DataItem { Kind = DataKind.Lock, Title = "a", Data = "a" });
        new DuckDbDataStore(path).Save(t);
        Execute(path, change + "; UPDATE meta SET value = '4' WHERE key = 'schema_version';");
        var before = File.ReadAllBytes(path);

        var store = new DuckDbDataStore(path);
        Assert.Contains("新しい版", Assert.Throws<NotSupportedException>(() => store.Load()).Message);
        Assert.Throws<NotSupportedException>(() => store.Save(t));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("CREATE TABLE sales (n INTEGER)")]
    [InlineData("CREATE TABLE items (n INTEGER)")]
    [InlineData("CREATE TABLE meta (n INTEGER); CREATE TABLE sales (n INTEGER)")]
    public void OtherDatabase_IsRejectedWithoutWriting(string create)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "other.duckdb");
        Execute(path, create);
        var before = File.ReadAllBytes(path);

        Assert.Throws<NotSupportedException>(() => DataImporter.ReadRecords(path));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    private static void Execute(string path, string sql)
    {
        using var con = new DuckDB.NET.Data.DuckDBConnection($"Data Source={path}");
        con.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    [Fact]
    public void V2Schema_IsMigratedToReadableColumns()
    {
        var path = Path.Combine(_dir, "v2.duckdb");
        Directory.CreateDirectory(_dir);
        using (var con = new DuckDB.NET.Data.DuckDBConnection($"Data Source={path}"))
        {
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE items (id INTEGER PRIMARY KEY, parent_id INTEGER NOT NULL, sort_order INTEGER NOT NULL,
                  kind UTINYINT NOT NULL, icon TINYINT NOT NULL, title VARCHAR NOT NULL, data VARCHAR NOT NULL,
                  macro VARCHAR NOT NULL, created_at TIMESTAMP, updated_at TIMESTAMP, image BLOB);
                CREATE TABLE meta (key VARCHAR PRIMARY KEY, value VARCHAR);
                INSERT INTO meta VALUES ('schema_version', '2');
                INSERT INTO items VALUES
                  (1, -1, 0, 20, 0, 'F', '', 'move=yes', NULL, NULL, NULL),
                  (2, 1, 1, 2, 1, 'd', '$Y', '', NULL, NULL, NULL),
                  (3, -1, 2, 8, 0, 'H', '', 'Count=5', NULL, NULL, NULL),
                  (4, 3, 3, 2, 9, '[画像]', '', '', NULL, NULL, '\x01\x02'::BLOB);
                """;
            cmd.ExecuteNonQuery();
        }

        var store = new DuckDbDataStore(path);
        var t = store.Load();
        var f = t.Roots[0];
        Assert.True(f.IsFolder && f.IsOpen && !f.IsHistoryFolder);
        Assert.Equal("move=yes", f.Macro);
        Assert.Equal(IconKind.Date, f.Children[0].Icon);
        Assert.Equal(DataKind.Lock, f.Children[0].Kind);
        Assert.True(t.Roots[1].IsHistoryFolder);
        Assert.Equal(new byte[] { 1, 2 }, t.Roots[1].Children[0].Image);
        Assert.Equal(IconKind.Image, t.Roots[1].Children[0].Icon);
        Assert.Equal("3", store.GetMeta("schema_version"));

        using (var con = new DuckDB.NET.Data.DuckDBConnection($"Data Source={path}"))
        {
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT string_agg(type || ':' || expanded || ':' || icon, ',' ORDER BY sort_order) FROM items";
            Assert.Equal("folder:true:default,data:false:date,history:false:default,data:false:image", cmd.ExecuteScalar());
        }
    }

    [Fact]
    public void History_DuplicateImageMovesToTop()
    {
        var t = new DataTree();
        var h = t.Add(new DataItem { Kind = DataKind.History, Title = "履歴", Macro = "count=10" });
        t.AddImageToHistoryFolders(new byte[] { 1, 2 }, "a");
        t.AddToHistoryFolders("text");
        t.AddImageToHistoryFolders(new byte[] { 1, 2 }, "a2");
        Assert.Equal(new[] { "a2", "text" }, h.Children.Select(c => c.Title));
    }
}
