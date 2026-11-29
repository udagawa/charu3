using Charu4.Core.Data;

namespace Charu4.Core.Storage;

/// <summary>.duckdb からのデータ取り込み (移行ツールとアプリのインポートで共用)。</summary>
public static class DataImporter
{
    /// <summary>他ソフト形式 (CLCL, HotClip など) を変換する移行ツール (本体とは別の exe)。</summary>
    public const string MigrateToolName = "charu4-migrate.exe";

    public sealed record Summary(int Total, int Folders, int HistoryFolders, int Items, int SkippedOneTime);

    /// <summary>Charu4 のデータ (.duckdb) を読み込む。Charu3 の .c3d や他ソフトの形式は移行ツールで変換する。</summary>
    public static List<FlatRecord> ReadRecords(string path)
    {
        if (Path.GetExtension(path).Equals(".duckdb", StringComparison.OrdinalIgnoreCase))
        {
            return new DuckDbDataStore(path).LoadRecords();
        }

        throw new NotSupportedException($"未対応の形式です: {path}\nCharu3 (.c3d) や他のソフトのデータは {MigrateToolName} で Charu4 のデータ (.duckdb) に変換してください。");
    }

    public static Summary Summarize(IReadOnlyCollection<FlatRecord> recs) => new(
        recs.Count,
        recs.Count(r => (r.Kind & DataKind.Folder) != 0),
        recs.Count(r => (r.Kind & DataKind.History) != 0),
        recs.Count(r => (r.Kind & DataKind.DataAll) != 0),
        recs.Count(r => (r.Kind & DataKind.OneTime) != 0));

    /// <summary>
    /// 読み込み済みのレコードを DuckDB に移行 (.c3d・他ソフト形式は移行ツール側で読む)。
    /// merge=true なら既存 DB の末尾 (ルート) に追加、false なら置換。
    /// </summary>
    public static Summary Migrate(IReadOnlyList<FlatRecord> recs, string outputDb, bool merge)
    {
        var store = new DuckDbDataStore(outputDb);
        DataTree tree = merge && store.Exists ? store.Load() : new DataTree();
        tree.AppendRecords(recs, null);
        store.Save(tree);
        return Summarize(recs);
    }
}
