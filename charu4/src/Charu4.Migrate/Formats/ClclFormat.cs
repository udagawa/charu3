using System.Globalization;
using Charu4.Core.Data;
using static Charu4.Migrate.Formats.LegacyFormatUtil;

namespace Charu4.Migrate.Formats;

/// <summary>
/// CLCL のデータ (旧 RW_CLCL.dll、読み込みのみ)。
/// 指定ファイルと同じフォルダの history.dat (履歴) と regist.dat (登録アイテム) を読む。
/// <code>
/// 項目: 種別(1: 01=データ 04=フォルダ 05=1階層上がる)
///   フォルダ: タイトル(NUL まで)
///   データ:   タイトル(NUL まで) 更新日時(16進, NUL まで) ウィンドウ名(NUL まで) ... 0x02 まで読み飛ばし
///   形式:     サイズ(10進, NUL まで) 形式名(NUL まで) ... 0x03 まで読み飛ばし  データ(サイズ分, NUL 含む)
///   2 つ目以降の形式は種別バイト無しで「形式」から始まる (先頭バイトが 10 より大きい)。
/// </code>
/// </summary>
public sealed class ClclFormat : IDataFormatPlugin
{
    public string FormatName => "CLCL";
    public string Extension => "dat";
    public bool CanRead => true;
    public bool CanWrite => false;

    public List<FlatRecord> Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("ファイルが見つかりません", path);
        }

        var result = new List<FlatRecord>();
        int nextId = 1;

        var history = Sibling(path, "history.dat");
        if (File.Exists(history))
        {
            int folderId = nextId++;
            result.Add(Rec(folderId, Root, DataKind.History, "@h履歴", "", "count=200\r\nClassHistory=20\r\n"));
            ReadClclFile(File.ReadAllBytes(history), folderId, result, ref nextId);
        }

        var regist = Sibling(path, "regist.dat");
        if (File.Exists(regist))
        {
            int folderId = nextId++;
            result.Add(Rec(folderId, Root, DataKind.Folder, "@t登録アイテム", ""));
            ReadClclFile(File.ReadAllBytes(regist), folderId, result, ref nextId);
        }
        return result;
    }

    private static void ReadClclFile(byte[] b, int rootParent, List<FlatRecord> result, ref int nextId)
    {
        int pos = 0;
        int parent = rootParent;
        var parents = new Stack<int>();

        // 現在の項目 (2 つ目以降の形式は直前の項目の続き)
        bool isData = false;
        bool textTaken = true;
        string title = "";
        DateTime time = DateTime.MinValue;

        while (pos < b.Length)
        {
            byte type = b[pos];
            if (type == 0x01 || type == 0x04)
            {
                pos++;
                if (!ReadUntilZero(b, ref pos, out var t))
                {
                    return;
                }
                if (type == 0x04)
                {
                    // フォルダ
                    if (t == "")
                    {
                        t = "フォルダ";
                    }
                    int id = nextId++;
                    result.Add(Rec(id, parent, DataKind.Folder, t, ""));
                    parents.Push(parent);
                    parent = id;
                    isData = false;
                    textTaken = true;
                    continue;
                }
                title = t;
                isData = true;
                textTaken = false;

                // 更新日時 (16 進)
                if (!ReadUntilZero(b, ref pos, out var hex))
                {
                    return;
                }
                time = FromTimeT(ParseHex(hex));
                // ウィンドウ名 (無視)
                if (!ReadUntilZero(b, ref pos, out _))
                {
                    return;
                }
                // 0x02 まで読み飛ばし
                if (!SkipUntil(b, ref pos, 0x02))
                {
                    return;
                }
            }
            else if (type == 0x05)
            {
                // 1 階層上がる
                pos++;
                if (parents.Count > 0)
                {
                    parent = parents.Pop();
                }
                isData = false;
                textTaken = true;
                continue;
            }
            else if ((sbyte)type <= 10)
            {
                return; // 不明なデータ
            }
            // それ以外は直前の項目の 2 つ目以降の形式

            // 形式
            if (!ReadUntilZero(b, ref pos, out var sizeText))
            {
                return;
            }
            int size = ParseDecimal(sizeText);
            if (!ReadUntilZero(b, ref pos, out var formatName))
            {
                return;
            }
            if (!SkipUntil(b, ref pos, 0x03))
            {
                return;
            }
            if (size <= 0 || pos + size > b.Length)
            {
                return;
            }
            var data = CString(b.AsSpan(pos, size));
            pos += size;

            if (formatName == "TEXT" && isData && !textTaken)
            {
                textTaken = true;
                var t = title;
                if (t == "")
                {
                    t = Left(data, 32).Replace("\n", "").Replace("\t", "");
                }
                result.Add(Rec(nextId++, parent, DataKind.Lock, t, data, "", time, time));
            }
        }
    }

    private static bool ReadUntilZero(byte[] b, ref int pos, out string s)
    {
        int start = pos;
        while (pos < b.Length && b[pos] != 0)
        {
            pos++;
        }
        if (pos >= b.Length)
        {
            s = "";
            return false;
        }
        s = Sjis.GetString(b, start, pos - start);
        pos++; // NUL
        return true;
    }

    private static bool SkipUntil(byte[] b, ref int pos, byte mark)
    {
        while (pos < b.Length)
        {
            if (b[pos++] == mark)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>sscanf("%x") 相当 (先頭の 16 進数字だけ読む)。</summary>
    private static long ParseHex(string s)
    {
        s = s.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            s = s[2..];
        }
        int n = 0;
        while (n < s.Length && Uri.IsHexDigit(s[n]))
        {
            n++;
        }
        if (n == 0)
        {
            return 0;
        }
        return uint.TryParse(s[..n], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    /// <summary>atoi 相当。</summary>
    private static int ParseDecimal(string s)
    {
        s = s.Trim();
        int n = 0;
        while (n < s.Length && char.IsAsciiDigit(s[n]))
        {
            n++;
        }
        return n > 0 && int.TryParse(s[..n], NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    public void Write(string path, IReadOnlyList<FlatRecord> records)
        => throw new NotSupportedException("CLCL 形式の書き込みには対応していません");

}
