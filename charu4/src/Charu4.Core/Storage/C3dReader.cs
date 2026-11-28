using System.Text;
using Charu4.Core.Data;

namespace Charu4.Core.Storage;

/// <summary>
/// 旧 Charu3 データファイル (*.c3d) の読み込み。
/// <code>
/// "Charu3Data1.0" (MBCS/Shift_JIS) または "Charu3Data1.1" (UTF-16LE)
/// 繰り返し: kind(1) icon(1) id(4) parentId(4) created(time_t) edited(time_t)
///           titleLen(4) title  dataLen(4) data  macroLen(4) macro   (Len はバイト数)
/// </code>
/// time_t はビルド環境により 4 バイト (VC6) / 8 バイト (VS2005 以降) のどちらもあり得るため自動判定する。
/// </summary>
public static class C3dReader
{
    public const string Format10 = "Charu3Data1.0";
    public const string Format11 = "Charu3Data1.1";

    static C3dReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public sealed class C3dFormatException(string message) : Exception(message);

    public static bool IsC3d(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var buf = new byte[Format10.Length];
            if (fs.Read(buf, 0, buf.Length) != buf.Length)
            {
                return false;
            }

            var h = Encoding.ASCII.GetString(buf);
            return h == Format10 || h == Format11;
        }
        catch { return false; }
    }

    public static List<FlatRecord> Read(string path) => Read(File.ReadAllBytes(path));

    public static List<FlatRecord> Read(byte[] bytes)
    {
        int hl = Format10.Length;
        if (bytes.Length < hl)
        {
            throw new C3dFormatException("ファイルが短すぎます");
        }

        var header = Encoding.ASCII.GetString(bytes, 0, hl);
        bool unicode = header switch
        {
            Format10 => false,
            Format11 => true,
            _ => throw new C3dFormatException($"Charu3 データファイルではありません (header={header})"),
        };
        var enc = unicode ? Encoding.Unicode : Encoding.GetEncoding(932);

        // 4 バイト time_t を優先し、ファイル末尾までちょうど読めた方を採用
        if (TryParse(bytes, hl, 4, enc, out var r4))
        {
            return r4;
        }

        if (TryParse(bytes, hl, 8, enc, out var r8))
        {
            return r8;
        }

        throw new C3dFormatException("データ部の解析に失敗しました (破損している可能性があります)");
    }

    private static bool TryParse(byte[] b, int pos, int timeSize, Encoding enc, out List<FlatRecord> result)
    {
        result = new List<FlatRecord>();
        int recHead = 1 + 1 + 4 + 4 + timeSize * 2;
        while (pos < b.Length)
        {
            if (pos + recHead > b.Length)
            {
                return false;
            }

            var kind = (DataKind)b[pos];
            var icon = (IconKind)(sbyte)b[pos + 1];
            int id = BitConverter.ToInt32(b, pos + 2);
            int parent = BitConverter.ToInt32(b, pos + 6);
            long created = timeSize == 4 ? BitConverter.ToInt32(b, pos + 10) : BitConverter.ToInt64(b, pos + 10);
            long edited = timeSize == 4 ? BitConverter.ToInt32(b, pos + 10 + timeSize) : BitConverter.ToInt64(b, pos + 10 + timeSize);
            pos += recHead;
            if (!ReadStr(b, ref pos, enc, out var title))
            {
                return false;
            }

            if (!ReadStr(b, ref pos, enc, out var data))
            {
                return false;
            }

            if (!ReadStr(b, ref pos, enc, out var macro))
            {
                return false;
            }

            if (created < 0)
            {
                created = 0;
            }

            if (edited < created)
            {
                edited = created;
            }

            if (icon < IconKind.Default)
            {
                icon = IconKind.Default;
            }

            result.Add(new FlatRecord(id, parent, kind, icon, title, data, macro, FromUnix(created), FromUnix(edited)));
        }
        return pos == b.Length;
    }

    private static bool ReadStr(byte[] b, ref int pos, Encoding enc, out string s)
    {
        s = "";
        if (pos + 4 > b.Length)
        {
            return false;
        }

        int len = BitConverter.ToInt32(b, pos);
        pos += 4;
        if (len < 0 || pos + len > b.Length)
        {
            return false;
        }

        s = enc.GetString(b, pos, len);
        int nul = s.IndexOf('\0');
        if (nul >= 0)
        {
            s = s[..nul];
        }

        pos += len;
        return true;
    }

    private static DateTime FromUnix(long sec) =>
        sec <= 0 ? DateTime.MinValue : DateTimeOffset.FromUnixTimeSeconds(sec).LocalDateTime;

    // ---- テスト・移行検証用の書き出し (旧形式) ----
    public static byte[] Write(IEnumerable<FlatRecord> records, bool unicode = true, int timeSize = 4)
    {
        var enc = unicode ? Encoding.Unicode : Encoding.GetEncoding(932);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes(unicode ? Format11 : Format10));
        foreach (var r in records)
        {
            w.Write((byte)r.Kind); w.Write((sbyte)r.Icon); w.Write(r.Id); w.Write(r.ParentId);
            long c = r.Created == DateTime.MinValue ? 0 : new DateTimeOffset(r.Created).ToUnixTimeSeconds();
            long e = r.Updated == DateTime.MinValue ? 0 : new DateTimeOffset(r.Updated).ToUnixTimeSeconds();
            if (timeSize == 4) { w.Write((int)c); w.Write((int)e); } else { w.Write(c); w.Write(e); }
            foreach (var s in new[] { r.Title, r.Data, r.Macro })
            {
                var bytes = enc.GetBytes(s);
                w.Write(bytes.Length); w.Write(bytes);
            }
        }
        return ms.ToArray();
    }
}
