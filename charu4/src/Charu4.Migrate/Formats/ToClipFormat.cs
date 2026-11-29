using Charu4.Core.Data;
using static Charu4.Migrate.Formats.LegacyFormatUtil;

namespace Charu4.Migrate.Formats;

/// <summary>
/// ToClip のデータ (旧 RW_ToClip.dll)。指定ファイルと同じフォルダの次のファイルを読み書きする。
/// <code>
/// clphistry.dat 履歴  : 件数(4) 繰り返し{ 長さ(4) テキスト(cp932) }
/// tctitle.dat   タイトル: 件数(4) 繰り返し{ 長さ(4) テキスト }
/// tctext.dat    定型文  : 件数(4) 繰り返し{ 長さ(4) テキスト }
/// </code>
/// 定型文はルート直下の項目だけを扱う (フォルダの中身は保存されない)。履歴フォルダは "%ClipHistory" として保存する。
/// 読み込み時は定型文の 1 件目を読み飛ばす (旧実装どおり)。
/// </summary>
public sealed class ToClipFormat : IDataFormatPlugin
{
    public const string HistoryFileName = "clphistry.dat";
    public const string TitleFileName = "tctitle.dat";
    public const string TextFileName = "tctext.dat";
    public const string HistoryMarker = "%ClipHistory";

    public string FormatName => "ToClip";
    public string Extension => "dat";
    public bool CanRead => true;
    public bool CanWrite => true;

    public List<FlatRecord> Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("ファイルが見つかりません", path);
        }

        var result = new List<FlatRecord>();
        int nextId = 1;

        // 履歴
        var hist = Sibling(path, HistoryFileName);
        if (File.Exists(hist))
        {
            var b = File.ReadAllBytes(hist);
            int pos = 0;
            if (TryReadInt(b, ref pos, out int count))
            {
                int folderId = nextId++;
                result.Add(Rec(folderId, Root, DataKind.History, "@r履歴", "", "count=50\r\n"));
                for (int i = 0; i < count; i++)
                {
                    if (!TryReadText(b, ref pos, out var data))
                    {
                        break;
                    }
                    result.Add(Rec(nextId++, folderId, DataKind.Lock, HistoryTitle(data), data));
                }
            }
        }

        // 定型文
        var titlePath = Sibling(path, TitleFileName);
        var textPath = Sibling(path, TextFileName);
        if (File.Exists(titlePath) && File.Exists(textPath))
        {
            var tb = File.ReadAllBytes(titlePath);
            var db = File.ReadAllBytes(textPath);
            int tp = 0;
            int dp = 0;
            if (TryReadInt(tb, ref tp, out int countT) && TryReadInt(db, ref dp, out int countD) && countT == countD)
            {
                for (int i = 0; i < countT; i++)
                {
                    if (!TryReadText(tb, ref tp, out var title) || !TryReadText(db, ref dp, out var data))
                    {
                        break;
                    }
                    if (i > 0)
                    {
                        result.Add(Rec(nextId++, Root, DataKind.Lock, title.Replace("\n", "\\n").Replace("\t", ""), data));
                    }
                }
            }
        }
        return result;
    }

    private static bool TryReadInt(byte[] b, ref int pos, out int v)
    {
        if (pos + 4 > b.Length)
        {
            v = 0;
            return false;
        }
        v = BitConverter.ToInt32(b, pos);
        pos += 4;
        return true;
    }

    private static bool TryReadText(byte[] b, ref int pos, out string s)
    {
        s = "";
        if (!TryReadInt(b, ref pos, out int size) || size < 0)
        {
            return false;
        }
        int n = Math.Min(size, b.Length - pos);
        s = CString(b.AsSpan(pos, n));
        pos += n;
        return true;
    }

    public void Write(string path, IReadOnlyList<FlatRecord> records)
    {
        var historyId = FindHistoryFolder(records)
            ?? throw new InvalidOperationException("履歴フォルダがないため ToClip 形式で保存できません");

        // 履歴
        using (var w = new BinaryWriter(File.Create(Sibling(path, HistoryFileName))))
        {
            var children = records.Where(r => r.ParentId == historyId).ToList();
            w.Write(children.Count);
            foreach (var r in children)
            {
                WriteText(w, r.Data);
            }
        }

        // 定型文 (ルート直下)
        var roots = records.Where(r => r.ParentId == Root).ToList();
        using var tw = new BinaryWriter(File.Create(Sibling(path, TitleFileName)));
        using var dw = new BinaryWriter(File.Create(Sibling(path, TextFileName)));
        tw.Write(roots.Count);
        dw.Write(roots.Count);
        foreach (var r in roots)
        {
            bool isHistory = (r.Kind & DataKind.History) != 0;
            WriteText(tw, isHistory ? HistoryMarker : r.Title);
            WriteText(dw, isHistory ? "" : r.Data);
        }
    }

    private static void WriteText(BinaryWriter w, string s)
    {
        var b = ToSjis(s);
        w.Write(b.Length);
        w.Write(b);
    }

}
