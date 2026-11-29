using System.Text;
using Charu4.Core.Data;

namespace Charu4.Migrate.Formats;

/// <summary>旧 RW_*.dll 移植用の共通処理 (Shift_JIS 文字列、C 文字列、タイトル生成など)。</summary>
internal static class LegacyFormatUtil
{
    public const int Root = -1;

    /// <summary>旧プラグインが使っていたセパレーターのタイトル。</summary>
    public const string SeparatorTitle = "━━━━━━━━━";

    static LegacyFormatUtil() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Shift_JIS (cp932)。変換できない文字は '?' になる。</summary>
    public static Encoding Sjis { get; } = CreateSjis();

    private static Encoding CreateSjis()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(932);
    }

    /// <summary>バイト列を C 文字列 (最初の NUL まで) として cp932 で文字列化する。</summary>
    public static string CString(ReadOnlySpan<byte> bytes)
    {
        int n = bytes.IndexOf((byte)0);
        if (n >= 0)
        {
            bytes = bytes[..n];
        }
        return Sjis.GetString(bytes);
    }

    /// <summary>cp932 のバイト列 (NUL なし)。</summary>
    public static byte[] ToSjis(string s) => Sjis.GetBytes(s);

    /// <summary>cp932 のバイト列 + 終端 NUL。</summary>
    public static byte[] ToSjisZ(string s)
    {
        var b = Sjis.GetBytes(s);
        var r = new byte[b.Length + 1];
        b.CopyTo(r, 0);
        return r;
    }

    /// <summary>旧 CString::Left(n) 相当。</summary>
    public static string Left(string s, int n) => s.Length <= n ? s : s[..n];

    /// <summary>履歴データのタイトル (先頭 32 文字、改行は "\n" 表記、タブ除去)。</summary>
    public static string HistoryTitle(string data)
        => Left(data, 32).Replace("\r", "").Replace("\n", "\\n").Replace("\t", "");

    /// <summary>time_t (秒) をローカル時刻に。0 以下なら MinValue。</summary>
    public static DateTime FromTimeT(long sec)
        => sec <= 0 ? DateTime.MinValue : DateTimeOffset.FromUnixTimeSeconds(sec).LocalDateTime;

    /// <summary>ファイルの作成日時 (旧 CFileStatus::m_ctime 相当)。</summary>
    public static DateTime FileCTime(string path)
    {
        try
        {
            return File.GetCreationTime(path);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    /// <summary>指定ファイルと同じフォルダにあるファイルのパス。</summary>
    public static string Sibling(string path, string fileName)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        return Path.Combine(string.IsNullOrEmpty(dir) ? "." : dir, fileName);
    }

    /// <summary>HotClip/QTClip 系の "\n" "\t" "\\" エスケープを展開する (それ以外の "\x" はそのまま残す)。</summary>
    public static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0)
        {
            return s;
        }
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                char n = s[i + 1];
                if (n == 'n')
                {
                    sb.Append('\n');
                    i++;
                    continue;
                }
                if (n == 't')
                {
                    sb.Append('\t');
                    i++;
                    continue;
                }
                if (n == '\\')
                {
                    sb.Append('\\');
                    i++;
                    continue;
                }
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>旧 fgets (テキストモード) 相当の行分割。"\r\n" は "\n" として扱い、行末の "\n" は含めない。</summary>
    public static List<string> ReadLines(string path)
    {
        var text = Sjis.GetString(File.ReadAllBytes(path)).Replace("\r\n", "\n");
        var lines = new List<string>(text.Split('\n'));
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }
        return lines;
    }

    public static FlatRecord Rec(int id, int parent, DataKind kind, string title, string data,
        string macro = "", DateTime? created = null, DateTime? updated = null, IconKind icon = IconKind.Default)
        => new(id, parent, kind, icon, title, data, macro, created ?? DateTime.MinValue, updated ?? created ?? DateTime.MinValue);

    /// <summary>最初の履歴フォルダの ID。無ければ null。</summary>
    public static int? FindHistoryFolder(IReadOnlyList<FlatRecord> records)
    {
        foreach (var r in records)
        {
            if ((r.Kind & DataKind.History) != 0)
            {
                return r.Id;
            }
        }
        return null;
    }
}
