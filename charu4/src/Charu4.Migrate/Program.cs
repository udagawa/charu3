using Charu4.Core.Storage;
using Charu4.Migrate;
using Charu4.Migrate.Formats;

// Charu3 のデータ (*.c3d)・設定 (Charu3.ini) や他ソフトのデータを Charu4 へ移行するツール (charu4-migrate.exe)。
// 移行の処理 (旧形式の読み込み・削った機能の置き換えと警告) は本体に組み込まず、このツールだけで扱う。
//   charu4-migrate <input.c3d> <output.duckdb> [--merge] [--force] [--format 形式名]
//   charu4-migrate --ini <Charu3.ini> [Charu4.toml]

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

if (args.Contains("--ini") && positional.Count >= 1)
{
    var src = positional[0];
    var dst = positional.Count >= 2 ? positional[1] : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(src)) ?? ".", Charu4.Core.Settings.Charu4Settings.FileName);
    if (!File.Exists(src))
    {
        Console.Error.WriteLine($"入力ファイルがありません: {src}");
        return 2;
    }
    if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine($"入力と出力が同じファイルです: {src}");
        return 2;
    }
    if (File.Exists(dst) && !force)
    {
        Console.Write($"{dst} は既に存在します。上書きしますか? [y/N] ");
        if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("中止しました。");
            return 3;
        }
    }
    try
    {
        var iniWarnings = Legacy.ConvertIni(src, dst);
        Console.WriteLine($"設定を変換しました: {dst}");
        Legacy.PrintWarnings(iniWarnings);
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"設定の変換に失敗しました: {ex.Message}");
        return 4;
    }
}

if (positional.Count < 1 || args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine($"""
        使い方: charu4-migrate <input.c3d> [output.duckdb] [--merge] [--force] [--format 形式名]
                charu4-migrate --ini <Charu3.ini> [Charu4.toml] [--force]

          input.c3d       Charu3 のデータファイル (Charu3Data1.0 / 1.1)
                          他ソフトの形式も可 (--format 参照)
          output.duckdb   出力先 (省略時は input と同じフォルダの Charu4.duckdb)
          --merge         既存 DB を残してルートに追加する
          --force, -y     既存 DB を確認なしで上書きする
          --format 形式名  入力の形式を指定する ({string.Join(" / ", FormatRegistry.All.Select(f => f.FormatName))})
                          省略時は拡張子から自動判別
          --ini           Charu3.ini を Charu4.toml (UTF-8) に変換する (出力省略時は同じフォルダの Charu4.toml)
        ※ ワンタイム項目は移行されません (Charu3 でも保存対象外)
        ※ Charu4 で削った機能 (和暦 $WH・修飾キー 2 度押し・効果音など) を使っていれば警告を出します。
          和暦 $WR は $WY に置き換えます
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

if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"入力と出力が同じファイルです: {input}\n出力ファイル名を指定してください。");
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

    var read = format is null && C3dReader.IsC3d(input) ? C3dReader.Read(input)
        : format is null && input.EndsWith(".duckdb", StringComparison.OrdinalIgnoreCase) ? DataImporter.ReadRecords(input)
        : FormatRegistry.Read(input, format);
    var warnings = new List<string>();
    var recs = Legacy.UpgradeRecords(read, warnings);
    var s = DataImporter.Migrate(recs, output, merge);
    Console.WriteLine($"""
        移行完了: {output}
          読み込み     {s.Total} 件
          フォルダ     {s.Folders} 件 (うち履歴フォルダ {s.HistoryFolders})
          データ       {s.Items} 件 (ワンタイム {s.SkippedOneTime} 件は除外)
        """);
    Legacy.PrintWarnings(warnings);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"移行に失敗しました: {ex.Message}");
    return 4;
}
