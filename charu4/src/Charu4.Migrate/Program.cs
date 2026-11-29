using Charu4.Core.Storage;
using Charu4.Migrate.Formats;

// Charu3 データファイル (*.c3d) や他ソフトのデータを Charu4 の DuckDB へ移行するツール (charu4-migrate.exe)。
// 他ソフト形式 (Formats/) は本体に組み込まず、このツールだけで扱う。
//   charu4-migrate <input.c3d> <output.duckdb> [--merge] [--force] [--format 形式名]

string? formatName = null;
var rest = new List<string>();
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--format" && i + 1 < args.Length)
    {
        formatName = args[++i];
    }
    else
    {
        rest.Add(args[i]);
    }
}
var positional = rest.Where(a => !a.StartsWith('-')).ToList();
bool merge = args.Contains("--merge");
bool force = args.Contains("--force") || args.Contains("-y");

if (positional.Count < 1 || args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine($"""
        使い方: charu4-migrate <input.c3d> [output.duckdb] [--merge] [--force] [--format 形式名]

          input.c3d       Charu3 のデータファイル (Charu3Data1.0 / 1.1)
                          他ソフトの形式も可 (--format 参照)
          output.duckdb   出力先 (省略時は input と同じフォルダの Charu4.duckdb)
          --merge         既存 DB を残してルートに追加する
          --force, -y     既存 DB を確認なしで上書きする
          --format 形式名  入力の形式を指定する ({string.Join(" / ", FormatRegistry.All.Select(f => f.FormatName))})
                          省略時は拡張子から自動判別
        ※ ワンタイム項目は移行されません (Charu3 でも保存対象外)
        """);
    return positional.Count < 1 ? 1 : 0;
}

IDataFormatPlugin? format = null;
if (formatName is not null)
{
    format = FormatRegistry.FindByName(formatName);
    if (format is null)
    {
        Console.Error.WriteLine($"未知の形式です: {formatName}");
        return 1;
    }
}

var input = positional[0];
var output = positional.Count >= 2
    ? positional[1]
    : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(input)) ?? ".", DuckDbDataStore.DefaultFileName);

if (!File.Exists(input))
{
    Console.Error.WriteLine($"入力ファイルがありません: {input}");
    return 2;
}

if (File.Exists(output) && !merge && !force)
{
    Console.Write($"{output} は既に存在します。上書きしますか? [y/N] ");
    var ans = Console.ReadLine();
    if (!string.Equals(ans?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("中止しました。");
        return 3;
    }
}

try
{
    if (File.Exists(output) && !merge)
    {
        File.Delete(output);
    }

    var recs = format is null && (C3dReader.IsC3d(input) || input.EndsWith(".duckdb", StringComparison.OrdinalIgnoreCase))
        ? DataImporter.ReadRecords(input)
        : FormatRegistry.Read(input, format);
    var s = DataImporter.Migrate(recs, output, merge);
    Console.WriteLine($"""
        移行完了: {output}
          読み込み     {s.Total} 件
          フォルダ     {s.Folders} 件 (うち履歴フォルダ {s.HistoryFolders})
          データ       {s.Items} 件 (ワンタイム {s.SkippedOneTime} 件は除外)
        """);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"移行に失敗しました: {ex.Message}");
    return 4;
}
