using Charu4.Core.Data;
using static Charu4.Migrate.Formats.LegacyFormatUtil;

namespace Charu4.Migrate.Formats;

/// <summary>
/// Quui のデータ (旧 RW_Quui.dll)。
/// <code>
/// ヘッダ 0xe7 0x23 0x00
/// タイトル (cp932) を 0x0d 0x0a 区切りで並べ、0x00 で終わり
/// 本文 (cp932) を 0x00 区切りで並べる
/// 末尾 0x00 0xe7 0x23 0x01
/// </code>
/// 読み込み時は空の履歴フォルダと、20 件ごとのフォルダ "n_Quuiデータ" を作る。書き込みはフォルダ以外の全項目を平坦に書く。
/// </summary>
public sealed class QuuiFormat : IDataFormatPlugin
{
    private static readonly byte[] Head = [0xe7, 0x23, 0x00];
    private static readonly byte[] Tail = [0x00, 0xe7, 0x23, 0x01];
    private const int ItemsPerFolder = 20;

    public string FormatName => "Quui";
    public string Extension => "qui";
    public bool CanRead => true;
    public bool CanWrite => true;

    public List<FlatRecord> Read(string path)
    {
        var b = File.ReadAllBytes(path);
        var time = FileCTime(path);
        if (b.Length < 3)
        {
            throw new InvalidDataException("Quui データファイルが短すぎます");
        }

        var titles = new List<string>();
        var texts = new List<string>();
        int pos = 3;
        int start = pos;
        bool inTitle = true;
        while (pos < b.Length)
        {
            byte c = b[pos];
            if (inTitle)
            {
                if (c == 0x0d)
                {
                    titles.Add(Sjis.GetString(b, start, pos - start));
                    pos += 2; // 0x0d 0x0a
                    start = pos;
                    continue;
                }
                if (c == 0x00)
                {
                    inTitle = false;
                    pos++;
                    start = pos;
                    continue;
                }
            }
            else if (c == 0x00)
            {
                texts.Add(Sjis.GetString(b, start, pos - start));
                pos++;
                start = pos;
                continue;
            }
            pos++;
        }

        var result = new List<FlatRecord>();
        int nextId = 1;
        result.Add(Rec(nextId++, Root, DataKind.History, "履歴フォルダ", "", "count=100\r\n", time));
        int folderId = Root;
        int n = Math.Min(titles.Count, texts.Count);
        for (int i = 0; i < n; i++)
        {
            if (i % ItemsPerFolder == 0)
            {
                var name = $"{i / ItemsPerFolder + 1}_Quuiデータ";
                folderId = nextId++;
                result.Add(Rec(folderId, Root, DataKind.Folder, name, name, "", time));
            }
            result.Add(Rec(nextId++, folderId, DataKind.Lock, titles[i], texts[i], "", time));
        }
        return result;
    }

    public void Write(string path, IReadOnlyList<FlatRecord> records)
    {
        var items = records.Where(r => (r.Kind & DataKind.FolderAll) == 0).ToList();
        using var fs = File.Create(path);
        fs.Write(Head);
        foreach (var r in items)
        {
            fs.Write(ToSjis(r.Title + "\r\n"));
        }
        fs.WriteByte(0x00);
        foreach (var r in items)
        {
            fs.Write(ToSjisZ(r.Data));
        }
        fs.Write(Tail);
    }

}
