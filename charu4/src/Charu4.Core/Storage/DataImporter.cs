using Charu4.Core.Data;

namespace Charu4.Core.Storage;

/// <summary>旧 .c3d / .duckdb からのデータ取り込み (移行ツールとアプリのインポートで共用)。</summary>
public static class DataImporter
{
    public sealed record Summary(int Total, int Folders, int HistoryFolders, int Items, int SkippedOneTime);

    /// <summary>ファイル形式を判別してレコードを読み込む。</summary>
    public static List<FlatRecord> ReadRecords(string path)
    {
        if (C3dReader.IsC3d(path))
        {
            return C3dReader.Read(path);
        }

        if (Path.GetExtension(path).Equals(".duckdb", StringComparison.OrdinalIgnoreCase))
        {
            return new DuckDbDataStore(path).LoadRecords();
        }

        throw new NotSupportedException($"未対応の形式です: {path}");
    }

    public static Summary Summarize(IReadOnlyCollection<FlatRecord> recs) => new(
        recs.Count,
        recs.Count(r => (r.Kind & DataKind.Folder) != 0),
        recs.Count(r => (r.Kind & DataKind.History) != 0),
        recs.Count(r => (r.Kind & DataKind.DataAll) != 0),
        recs.Count(r => (r.Kind & DataKind.OneTime) != 0));

    /// <summary>
    /// 旧データを DuckDB に移行。merge=true なら既存 DB の末尾 (ルート) に追加、false なら置換。
    /// </summary>
    public static Summary Migrate(string inputPath, string outputDb, bool merge)
    {
        var recs = ReadRecords(inputPath);
        var store = new DuckDbDataStore(outputDb);
        DataTree tree = merge && store.Exists ? store.Load() : new DataTree();
        tree.AppendRecords(recs, null);
        store.Save(tree);
        return Summarize(recs);
    }
}
