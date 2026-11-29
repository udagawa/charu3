using System.Text;
using Charu4.Core.Data;
using static Charu4.Migrate.Formats.LegacyFormatUtil;

namespace Charu4.Migrate.Formats;

/// <summary>
/// HotClip のデータ (旧 RW_HotClip.dll)。
/// 読み込み: 同じフォルダの HotClip.hch (履歴) と指定した定型文テキスト (*.txt)。
/// 書き込み: 履歴フォルダの内容を HotClip.hch にだけ書く (定型文 *.txt は更新しない)。
/// <code>
/// HotClip.hch: "HotClip Clipboard History Data File" 0x0d 0x0a
///   繰り返し: 0x13 0x14  長さ(4)  文字データ(cp932)  0x05 0x04 0x0d 0x0a
/// 定型文: [[フォルダ / ]] / [&lt;データ&gt;]タイトル / [=Separator=] / [=Break=] / [=BarBreak=] / [#コメント
///   エスケープ \n \t \\
/// </code>
/// </summary>
public sealed class HotClipFormat : IDataFormatPlugin
{
    public const string HistoryFileName = "HotClip.hch";
    private const string Header = "HotClip Clipboard History Data File";
    private static readonly byte[] EntryHead = [0x13, 0x14];
    private static readonly byte[] EntryTail = [0x05, 0x04, 0x0d, 0x0a];

    public string FormatName => "hotclip";
    public string Extension => "txt";
    public bool CanRead => true;
    public bool CanWrite => true;

    public List<FlatRecord> Read(string path)
    {
        var result = new List<FlatRecord>();
        int nextId = 1;

        // 履歴ファイル
        var hch = Sibling(path, HistoryFileName);
        if (File.Exists(hch))
        {
            ReadHistory(File.ReadAllBytes(hch), result, ref nextId);
        }

        // 定型文テキスト
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("ファイルが見つかりません", path);
        }
        var folders = new Stack<int>();
        foreach (var line in ReadLines(path))
        {
            var text = line.Replace("\t", "").Replace("\n", "").Replace("\r", "");
            int parent = folders.Count == 0 ? Root : folders.Peek();
            if (text.StartsWith("[[", StringComparison.Ordinal))
            {
                // フォルダ
                var name = text[2..];
                int id = nextId++;
                result.Add(Rec(id, parent, DataKind.Folder, name, name));
                folders.Push(id);
            }
            else if (text.StartsWith("]]", StringComparison.Ordinal))
            {
                // フォルダ終わり
                if (folders.Count > 0)
                {
                    folders.Pop();
                }
            }
            else if (text.StartsWith("[<", StringComparison.Ordinal))
            {
                // タイトル付き [<データ>]タイトル
                int end = text.IndexOf(">]", StringComparison.Ordinal);
                string title;
                string data;
                if (end >= 0)
                {
                    title = text[(end + 2)..];
                    data = Unescape(text[2..end]);
                }
                else
                {
                    title = text[1..];
                    data = "";
                }
                result.Add(Rec(nextId++, parent, DataKind.Lock, title, data));
            }
            else if (text == "[=Separator=]")
            {
                result.Add(Rec(nextId++, parent, DataKind.Lock, SeparatorTitle, ""));
            }
            else if (text == "[=Break=]" || text == "[=BarBreak=]" || text.StartsWith("[#", StringComparison.Ordinal))
            {
                continue; // 無視
            }
            else if (text != "")
            {
                result.Add(Rec(nextId++, parent, DataKind.Lock, text, Unescape(text)));
            }
        }
        return result;
    }

    private static void ReadHistory(byte[] b, List<FlatRecord> result, ref int nextId)
    {
        if (b.Length < Header.Length || Encoding.ASCII.GetString(b, 0, Header.Length) != Header)
        {
            return;
        }
        int pos = Header.Length;
        if (pos >= b.Length)
        {
            return; // 改行 2 バイトが読めない
        }
        pos += 2;

        int folderId = nextId++;
        result.Add(Rec(folderId, Root, DataKind.History, "@r履歴フォルダ", "", "count=100\r\n"));
        while (true)
        {
            if (pos >= b.Length)
            {
                break;
            }
            pos += 2; // 0x13 0x14
            if (pos + 4 > b.Length)
            {
                break;
            }
            int size = BitConverter.ToInt32(b, pos);
            pos += 4;
            if (size < 0)
            {
                break;
            }
            int n = Math.Min(size, b.Length - pos);
            var data = CString(b.AsSpan(pos, n));
            pos += n;
            result.Add(Rec(nextId++, folderId, DataKind.Lock, HistoryTitle(data), data));
            if (pos >= b.Length)
            {
                break;
            }
            pos += 4; // 0x05 0x04 0x0d 0x0a
        }
    }

    public void Write(string path, IReadOnlyList<FlatRecord> records)
    {
        var historyId = FindHistoryFolder(records)
            ?? throw new InvalidOperationException("履歴フォルダがないため HotClip.hch を書き出せません");

        using var fs = File.Create(Sibling(path, HistoryFileName));
        fs.Write(Encoding.ASCII.GetBytes(Header + "\r\n"));
        foreach (var r in records)
        {
            if (r.ParentId != historyId)
            {
                continue;
            }
            var d = ToSjisZ(r.Data);
            fs.Write(EntryHead);
            fs.Write(BitConverter.GetBytes(d.Length));
            fs.Write(d);
            fs.Write(EntryTail);
        }
    }
}
