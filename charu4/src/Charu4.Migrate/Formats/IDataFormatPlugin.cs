using Charu4.Core.Data;

namespace Charu4.Migrate.Formats;

/// <summary>
/// 他のクリップボードソフトのデータ形式 (旧 RW_*.dll の readDataFile / writeDataFile)。
/// 本体には組み込まず、移行ツールだけで使う。
/// </summary>
public interface IDataFormatPlugin
{
    /// <summary>形式名 (旧 getFormatName。例 "CLCL")。</summary>
    string FormatName { get; }

    /// <summary>拡張子 (ドットなし。旧 getExtension)。</summary>
    string Extension { get; }

    bool CanRead { get; }
    bool CanWrite { get; }

    /// <summary>ファイルを読み込みフラットなレコード (親 ID 方式、ルートは -1) にする。</summary>
    List<FlatRecord> Read(string path);

    /// <summary>レコードを書き出す (親 ID 方式、表示順)。</summary>
    void Write(string path, IReadOnlyList<FlatRecord> records);
}

/// <summary>移行ツールが扱える他ソフトの形式一覧。</summary>
public static class FormatRegistry
{
    public static IReadOnlyList<IDataFormatPlugin> All { get; } =
    [
        new Charu2Format(), new ClclFormat(), new HotClipFormat(), new QTClipFormat(), new QuuiFormat(), new ToClipFormat(),
    ];

    public static IDataFormatPlugin? FindByName(string? name)
    {
        return All.FirstOrDefault(f => string.Equals(f.FormatName, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>拡張子が一致する形式 (dat / txt は複数ある)。</summary>
    public static IEnumerable<IDataFormatPlugin> ByExtension(string path)
    {
        var ext = Path.GetExtension(path).TrimStart('.');
        if (string.Equals(ext, "cdt", StringComparison.OrdinalIgnoreCase))
        {
            // Charu2 は dat と cdt の 2 つの拡張子がある
            return All.OfType<Charu2Format>();
        }
        return All.Where(f => ext.Length > 0 && string.Equals(f.Extension, ext, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>形式指定があればそれで、無ければ拡張子が一致する形式を順に試して読む。</summary>
    public static List<FlatRecord> Read(string path, IDataFormatPlugin? format)
    {
        if (format is not null)
        {
            return format.Read(path);
        }
        Exception? last = null;
        foreach (var f in ByExtension(path).Where(f => f.CanRead))
        {
            try
            {
                var recs = f.Read(path);
                if (recs.Count > 0)
                {
                    return recs;
                }
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw new NotSupportedException($"形式を判別できません。charu4-migrate.exe の --format で形式を指定してください: {path}", last);
    }
}
