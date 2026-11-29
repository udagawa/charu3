using Charu4.Core.Data;
using DuckDB.NET.Data;

namespace Charu4.Core.Storage;

/// <summary>
/// DuckDB にデータツリーを保存/読み込みする。
/// 保存はトランザクション内で全件置換 (旧版の「毎回全体を書き出す」仕様に合わせる)。
/// </summary>
public sealed class DuckDbDataStore
{
    public const int SchemaVersion = 2;
    public const string DefaultFileName = "Charu4.duckdb";

    public string FilePath { get; }

    public DuckDbDataStore(string filePath) => FilePath = filePath;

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
        con.Open();
        EnsureSchema(con);
        return con;
    }

    private static void EnsureSchema(DuckDBConnection con)
    {
        Exec(con, """
            CREATE TABLE IF NOT EXISTS items (
              id          INTEGER PRIMARY KEY,
              parent_id   INTEGER NOT NULL,
              sort_order  INTEGER NOT NULL,
              kind        UTINYINT NOT NULL,
              icon        TINYINT NOT NULL,
              title       VARCHAR NOT NULL,
              data        VARCHAR NOT NULL,
              macro       VARCHAR NOT NULL,
              created_at  TIMESTAMP,
              updated_at  TIMESTAMP
            );
            CREATE TABLE IF NOT EXISTS meta (key VARCHAR PRIMARY KEY, value VARCHAR);
            -- v2: 画像の履歴 (PNG)
            ALTER TABLE items ADD COLUMN IF NOT EXISTS image BLOB;
            """);
        Exec(con, $"INSERT OR REPLACE INTO meta VALUES ('schema_version', '{SchemaVersion}');");
    }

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
            SELECT id, parent_id, kind, icon, title, data, macro, created_at, updated_at, image
            FROM items ORDER BY sort_order
            """;
        using var r = cmd.ExecuteReader();
        var list = new List<FlatRecord>();
        while (r.Read())
        {
            list.Add(new FlatRecord(
                r.GetInt32(0), r.GetInt32(1),
                (DataKind)r.GetByte(2), (IconKind)r.GetFieldValue<sbyte>(3),
                r.GetString(4), r.GetString(5), r.GetString(6),
                r.IsDBNull(7) ? DateTime.MinValue : r.GetDateTime(7),
                r.IsDBNull(8) ? DateTime.MinValue : r.GetDateTime(8),
                r.IsDBNull(9) ? null : ReadBlob(r, 9)));
        }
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
                    .AppendValue((byte)x.Kind)
                    .AppendValue((sbyte)x.Icon)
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
