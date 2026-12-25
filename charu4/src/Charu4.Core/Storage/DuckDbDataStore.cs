using Charu4.Core.Data;
using DuckDB.NET.Data;

namespace Charu4.Core.Storage;

/// <summary>
/// DuckDB にデータツリーを保存/読み込みする。
/// 保存は前回読み込み/保存した内容との差分だけを書く (I5)。最初の保存 (読み込んでいない場合) だけ全件置換。
/// </summary>
public sealed class DuckDbDataStore
{
    public const int SchemaVersion = 3;
    public const string DefaultFileName = "Charu4.duckdb";

    public string FilePath { get; }

    public DuckDbDataStore(string filePath) => FilePath = filePath;

    /// <summary>DB に入っている内容 (id → レコードと表示順)。null なら不明 (次の保存は全件置換)。</summary>
    private Dictionary<int, (FlatRecord Rec, int Order)>? _saved;

    public bool Exists => File.Exists(FilePath);

    private DuckDBConnection Open()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(FilePath));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // パスに ';' などが含まれても接続文字列のオプションとして解釈されないよう Builder を使う。
        // データファイルを開くだけなので、拡張機能の自動ダウンロード/ロードと外部ファイルへのアクセスは無効にする
        // (受け取った .duckdb を開いたときに通信や他ファイルの読み書きが起きないように)。
        var csb = new DuckDBConnectionStringBuilder { DataSource = FilePath };
        csb["autoinstall_known_extensions"] = "false";
        csb["autoload_known_extensions"] = "false";
        csb["enable_external_access"] = "false";
        var con = new DuckDBConnection(csb.ConnectionString);
        try
        {
            con.Open();
            EnsureSchema(con);
            return con;
        }
        catch
        {
            con.Dispose(); // 開けないファイルをつかんだままにしない
            throw;
        }
    }

    // v3 (I14): Charu3 のビットフラグ・数値をやめ、DuckDB の CLI などで見ても分かる列にする
    private const string CreateItems = """
        CREATE TABLE IF NOT EXISTS {0} (
          id          INTEGER PRIMARY KEY,
          parent_id   INTEGER NOT NULL,                 -- ルートは -1
          sort_order  INTEGER NOT NULL,                 -- 表示順
          type        VARCHAR NOT NULL CHECK (type IN ('data', 'onetime', 'folder', 'history')),
          expanded    BOOLEAN NOT NULL DEFAULT false,   -- フォルダが開いているか
          icon        VARCHAR NOT NULL DEFAULT 'default',
          title       VARCHAR NOT NULL,
          data        VARCHAR NOT NULL,
          options     VARCHAR NOT NULL DEFAULT '',      -- 拡張マクロ (key=value の行)
          created_at  TIMESTAMP,
          updated_at  TIMESTAMP,
          image       BLOB                              -- 画像の項目の PNG
        );
        """;

    /// <summary>
    /// テーブルを用意し、古い版なら移行する。新しい版の Charu4 のデータや Charu4 のものでない DuckDB のファイルは、
    /// 何も書き込まずに例外にする。
    /// </summary>
    private static void EnsureSchema(DuckDBConnection con)
    {
        int? version = ReadSchemaVersion(con);
        if (version > SchemaVersion)
        {
            throw new NotSupportedException(
                $"新しい版の Charu4 のデータです (schema_version = {version}、この Charu4 は {SchemaVersion} まで)。新しい Charu4 で開いてください。");
        }
        if (!HasColumn(con, "items", "parent_id") && HasOtherTables(con))
        {
            throw new NotSupportedException("Charu4 のデータではありません。");
        }
        Exec(con, "CREATE TABLE IF NOT EXISTS meta (key VARCHAR PRIMARY KEY, value VARCHAR);");
        if (HasColumn(con, "items", "kind"))
        {
            MigrateFromV2(con);
        }
        Exec(con, string.Format(System.Globalization.CultureInfo.InvariantCulture, CreateItems, "items"));
        if (version != SchemaVersion)
        {
            Exec(con, $"INSERT OR REPLACE INTO meta VALUES ('schema_version', '{SchemaVersion}');");
        }
    }

    /// <summary>ファイルの schema_version。無ければ (新しいファイル・v1 など) null。</summary>
    private static int? ReadSchemaVersion(DuckDBConnection con)
    {
        if (!HasColumn(con, "meta", "key") || !HasColumn(con, "meta", "value"))
        {
            return null;
        }
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT CAST(value AS VARCHAR) FROM meta WHERE CAST(key AS VARCHAR) = 'schema_version'";
        return int.TryParse(cmd.ExecuteScalar() as string, System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : null;
    }

    /// <summary>meta 以外のテーブルがあるか。</summary>
    private static bool HasOtherTables(DuckDBConnection con)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM duckdb_tables() WHERE NOT internal AND table_name <> 'meta'";
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    private static bool HasColumn(DuckDBConnection con, string table, string column)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM duckdb_columns() WHERE table_name = $t AND column_name = $c";
        cmd.Parameters.Add(new DuckDBParameter("t", table));
        cmd.Parameters.Add(new DuckDBParameter("c", column));
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>v1/v2 (kind のビットフラグ・icon の数値・macro 列) から v3 に移行する。</summary>
    private static void MigrateFromV2(DuckDBConnection con)
    {
        var iconCase = string.Join(" ", Enum.GetValues<IconKind>().Select(i => $"WHEN {(int)i} THEN '{IconName(i)}'"));
        using var tx = con.BeginTransaction();
        Exec(con, "ALTER TABLE items ADD COLUMN IF NOT EXISTS image BLOB;");
        Exec(con, "DROP TABLE IF EXISTS items_v3;");
        Exec(con, string.Format(System.Globalization.CultureInfo.InvariantCulture, CreateItems, "items_v3"));
        Exec(con, $"""
            INSERT INTO items_v3
            SELECT id, parent_id, sort_order,
                   CASE WHEN kind & 8 <> 0 THEN 'history' WHEN kind & 4 <> 0 THEN 'folder'
                        WHEN kind & 1 <> 0 THEN 'onetime' ELSE 'data' END,
                   kind & 16 <> 0,
                   CASE icon {iconCase} ELSE CAST(icon AS VARCHAR) END,
                   title, data, macro, created_at, updated_at, image
            FROM items;
            DROP TABLE items;
            ALTER TABLE items_v3 RENAME TO items;
            """);
        tx.Commit();
    }

    internal static string TypeName(DataKind k) =>
        (k & DataKind.History) != 0 ? "history"
        : (k & DataKind.Folder) != 0 ? "folder"
        : (k & DataKind.OneTime) != 0 ? "onetime"
        : "data";

    internal static DataKind KindOf(string type, bool expanded)
    {
        var k = type switch
        {
            "history" => DataKind.History,
            "folder" => DataKind.Folder,
            "onetime" => DataKind.OneTime,
            _ => DataKind.Lock,
        };
        return expanded && (k & DataKind.FolderAll) != 0 ? k | DataKind.FolderOpen : k;
    }

    internal static string IconName(IconKind i) =>
        Enum.IsDefined(i) ? i.ToString().ToLowerInvariant() : ((int)i).ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal static IconKind IconOf(string name) =>
        Enum.TryParse<IconKind>(name, ignoreCase: true, out var i) ? i : IconKind.Default;

    private static void Exec(DuckDBConnection con, string sql)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    /// <summary>全レコードを表示順 (親ごとに sort_order 順) で読み込む。</summary>
    public List<FlatRecord> LoadRecords()
    {
        using var con = Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            SELECT id, parent_id, type, expanded, icon, title, data, options, created_at, updated_at, image
            FROM items ORDER BY sort_order
            """;
        using var r = cmd.ExecuteReader();
        var list = new List<FlatRecord>();
        while (r.Read())
        {
            list.Add(new FlatRecord(
                r.GetInt32(0), r.GetInt32(1),
                KindOf(r.GetString(2), r.GetBoolean(3)), IconOf(r.GetString(4)),
                r.GetString(5), r.GetString(6), r.GetString(7),
                r.IsDBNull(8) ? DateTime.MinValue : r.GetDateTime(8),
                r.IsDBNull(9) ? DateTime.MinValue : r.GetDateTime(9),
                r.IsDBNull(10) ? null : ReadBlob(r, 10)));
        }
        _saved = Snapshot(list);
        return list;
    }

    private static byte[] ReadBlob(System.Data.Common.DbDataReader r, int col)
    {
        using var s = r.GetStream(col);
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public DataTree Load(int maxIdSeed = 0) => DataTree.FromRecords(LoadRecords(), maxIdSeed);

    /// <summary>ツリー全体を保存 (ワンタイム項目等は除外)。</summary>
    public void Save(DataTree tree) => SaveRecords(tree.ToRecords(forSave: true));

    /// <summary>指定項目 (とその子孫) を別 DB にエクスポート。</summary>
    public void Export(DataItem item) =>
        SaveRecords(DataTree.ToRecords(new[] { item }, forSave: true, overrideTopParent: DataItem.RootId));

    public void SaveRecords(IEnumerable<FlatRecord> records)
    {
        var list = records.ToList();
        if (_saved is not null && list.Select(x => x.Id).Distinct().Count() == list.Count)
        {
            SaveDiff(list, _saved);
        }
        else
        {
            SaveAll(list);
        }
        _saved = Snapshot(list);
    }

    private static Dictionary<int, (FlatRecord, int)>? Snapshot(List<FlatRecord> list)
    {
        var d = new Dictionary<int, (FlatRecord, int)>(list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            if (!d.TryAdd(list[i].Id, (list[i], i)))
            {
                return null; // ID が重複している (読み込み時は採番し直されるので、次回は全件置換にする)
            }
        }
        return d;
    }

    /// <summary>表示順以外の内容が同じか。画像は同じ配列なら比較しない。</summary>
    public static bool SameContent(FlatRecord a, FlatRecord b)
    {
        return a.ParentId == b.ParentId && a.Kind == b.Kind && a.Icon == b.Icon
            && a.Title == b.Title && a.Data == b.Data && a.Macro == b.Macro
            && a.Created == b.Created && a.Updated == b.Updated
            && (ReferenceEquals(a.Image, b.Image) || a.Image is not null && b.Image is not null && a.Image.AsSpan().SequenceEqual(b.Image));
    }

    /// <summary>前回の内容との差分 (削除・追加/変更・並び順) だけを書く。変化が無ければ DB を開かない。</summary>
    private void SaveDiff(List<FlatRecord> list, Dictionary<int, (FlatRecord Rec, int Order)> saved)
    {
        var ids = new HashSet<int>(list.Select(x => x.Id));
        var deleted = saved.Keys.Where(id => !ids.Contains(id)).ToList();
        var upserts = new List<(FlatRecord Rec, int Order)>();
        var reorders = new List<(int Id, int Order)>();
        for (int i = 0; i < list.Count; i++)
        {
            var x = list[i];
            if (!saved.TryGetValue(x.Id, out var old) || !SameContent(old.Rec, x))
            {
                upserts.Add((x, i));
            }
            else if (old.Order != i)
            {
                reorders.Add((x.Id, i));
            }
        }
        if (deleted.Count == 0 && upserts.Count == 0 && reorders.Count == 0)
        {
            return;
        }

        using var con = Open();
        using var tx = con.BeginTransaction();
        // ID・表示順は整数なので SQL に直接埋め込む (文字列値はパラメーターで渡す)
        foreach (var chunk in deleted.Chunk(1000))
        {
            Exec(con, $"DELETE FROM items WHERE id IN ({string.Join(',', chunk)});");
        }
        foreach (var chunk in reorders.Chunk(1000))
        {
            Exec(con, "UPDATE items SET sort_order = v.o FROM (VALUES " + string.Join(',', chunk.Select(r => $"({r.Id},{r.Order})")) +
                ") AS v(id, o) WHERE items.id = v.id;");
        }
        if (upserts.Count > 0)
        {
            using var cmd = con.CreateCommand();
            cmd.CommandText = """
                INSERT OR REPLACE INTO items (id, parent_id, sort_order, type, expanded, icon, title, data, options, created_at, updated_at, image)
                VALUES ($id, $parent, $order, $type, $expanded, $icon, $title, $data, $macro, $created, $updated, $image)
                """;
            foreach (var (x, order) in upserts)
            {
                cmd.Parameters.Clear();
                cmd.Parameters.Add(new DuckDBParameter("id", x.Id));
                cmd.Parameters.Add(new DuckDBParameter("parent", x.ParentId));
                cmd.Parameters.Add(new DuckDBParameter("order", order));
                cmd.Parameters.Add(new DuckDBParameter("type", TypeName(x.Kind)));
                cmd.Parameters.Add(new DuckDBParameter("expanded", (x.Kind & DataKind.FolderOpen) != 0));
                cmd.Parameters.Add(new DuckDBParameter("icon", IconName(x.Icon)));
                cmd.Parameters.Add(new DuckDBParameter("title", x.Title ?? ""));
                cmd.Parameters.Add(new DuckDBParameter("data", x.Data ?? ""));
                cmd.Parameters.Add(new DuckDBParameter("macro", x.Macro ?? ""));
                cmd.Parameters.Add(new DuckDBParameter("created", x.Created == DateTime.MinValue ? (object)DBNull.Value : x.Created));
                cmd.Parameters.Add(new DuckDBParameter("updated", x.Updated == DateTime.MinValue ? (object)DBNull.Value : x.Updated));
                cmd.Parameters.Add(new DuckDBParameter("image", x.Image is null ? (object)DBNull.Value : x.Image));
                cmd.ExecuteNonQuery();
            }
        }
        Exec(con, $"INSERT OR REPLACE INTO meta VALUES ('saved_at', '{DateTime.Now:O}');");
        tx.Commit();
    }

    /// <summary>全件置換。</summary>
    private void SaveAll(List<FlatRecord> list)
    {
        using var con = Open();
        using var tx = con.BeginTransaction();
        Exec(con, "DELETE FROM items;");
        using (var app = con.CreateAppender("items"))
        {
            int order = 0;
            foreach (var x in list)
            {
                app.CreateRow()
                    .AppendValue(x.Id)
                    .AppendValue(x.ParentId)
                    .AppendValue(order++)
                    .AppendValue(TypeName(x.Kind))
                    .AppendValue((x.Kind & DataKind.FolderOpen) != 0)
                    .AppendValue(IconName(x.Icon))
                    .AppendValue(x.Title ?? "")
                    .AppendValue(x.Data ?? "")
                    .AppendValue(x.Macro ?? "")
                    .AppendValue(x.Created == DateTime.MinValue ? (DateTime?)null : x.Created)
                    .AppendValue(x.Updated == DateTime.MinValue ? (DateTime?)null : x.Updated)
                    .AppendValue(x.Image)
                    .EndRow();
            }
        }
        Exec(con, $"INSERT OR REPLACE INTO meta VALUES ('saved_at', '{DateTime.Now:O}');");
        tx.Commit();
    }

    public string? GetMeta(string key)
    {
        using var con = Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT value FROM meta WHERE key = $key";
        cmd.Parameters.Add(new DuckDBParameter("key", key));
        return cmd.ExecuteScalar() as string;
    }
}
