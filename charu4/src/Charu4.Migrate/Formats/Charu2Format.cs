using Charu4.Core.Data;
using static Charu4.Migrate.Formats.LegacyFormatUtil;

namespace Charu4.Migrate.Formats;

/// <summary>
/// Charu2 データファイル (旧 RW_Charu2.dll)。
/// <code>
/// データ数(4)
/// 繰り返し: 種別(1: 0=通常 1=ロック 2=フォルダ 3=履歴) 開閉(1) アイコン(1: 200=履歴フォルダ) 未使用(1)
///           ID(4) 親ID(4) タイトル長(4) タイトル(cp932, NUL 込み) 本文長(4) 本文(cp932, NUL 込み)
/// </code>
/// </summary>
public sealed class Charu2Format : IDataFormatPlugin
{
    private const byte C2Normal = 0;
    private const byte C2Lock = 1;
    private const byte C2Folder = 2;
    private const byte C2Rireki = 3;
    private const byte C2RirekiIcon = 200;

    public string FormatName => "Charu2";
    public string Extension => "dat";
    public bool CanRead => true;
    public bool CanWrite => true;

    public List<FlatRecord> Read(string path)
    {
        // 旧実装は拡張子 dat / cdt 以外を拒否していた
        var ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        if (ext != "dat" && ext != "cdt")
        {
            throw new InvalidDataException($"Charu2 データファイルの拡張子は dat または cdt です: {path}");
        }

        var bytes = File.ReadAllBytes(path);
        var raw = new List<(int Id, int Parent, DataKind Kind, IconKind Icon, string Title, string Data)>();
        int pos = 4; // データ数 (使わない)
        if (bytes.Length < 4)
        {
            throw new InvalidDataException("Charu2 データファイルが短すぎます");
        }

        while (true)
        {
            if (pos + 4 + 4 + 4 + 4 > bytes.Length)
            {
                break;
            }
            byte c2kind = bytes[pos];
            bool open = bytes[pos + 1] != 0;
            sbyte icon = (sbyte)bytes[pos + 2];
            pos += 4;
            int id = BitConverter.ToInt32(bytes, pos);
            int parent = BitConverter.ToInt32(bytes, pos + 4);
            pos += 8;

            string? title = ReadSized(bytes, ref pos);
            if (title is null)
            {
                break;
            }
            string? data = ReadSized(bytes, ref pos);
            if (data is null)
            {
                break;
            }

            DataKind kind = c2kind switch
            {
                C2Normal => DataKind.OneTime,
                C2Lock => DataKind.Lock,
                C2Folder => DataKind.Folder,
                C2Rireki => DataKind.History,
                _ => (DataKind)c2kind,
            };
            if (open)
            {
                kind |= DataKind.FolderOpen;
            }
            if ((byte)icon == C2RirekiIcon)
            {
                kind = DataKind.History;
            }
            var iconKind = icon < 0 || !Enum.IsDefined((IconKind)icon) ? IconKind.Default : (IconKind)icon;
            raw.Add((id, parent, kind, iconKind, title, data));
        }

        // ID 0 には新しい ID を振る
        int next = 1;
        foreach (var r in raw)
        {
            next = Math.Max(next, r.Id + 1);
        }
        var result = new List<FlatRecord>(raw.Count);
        foreach (var r in raw)
        {
            int id = r.Id != 0 ? r.Id : next++;
            // フォルダは本文を拡張用文字列 (フォルダ設定) にも入れる
            string macro = (r.Kind & DataKind.FolderAll) != 0 ? r.Data : "";
            result.Add(new FlatRecord(id, r.Parent, r.Kind, r.Icon, r.Title, r.Data, macro, DateTime.MinValue, DateTime.MinValue));
        }
        return result;
    }

    /// <summary>長さ(4) + バイト列を読む。足りなければ null。</summary>
    private static string? ReadSized(byte[] bytes, ref int pos)
    {
        if (pos + 4 > bytes.Length)
        {
            return null;
        }
        int size = BitConverter.ToInt32(bytes, pos);
        pos += 4;
        if (size < 0)
        {
            return null;
        }
        int n = Math.Min(size, bytes.Length - pos);
        var s = CString(bytes.AsSpan(pos, n));
        pos += n;
        return s;
    }

    public void Write(string path, IReadOnlyList<FlatRecord> records)
    {
        // ワンタイム項目と「終了時クリア」の履歴フォルダ直下の項目は保存しない
        var endClear = new HashSet<int>();
        var list = new List<FlatRecord>();
        foreach (var r in records)
        {
            if ((r.Kind & DataKind.History) != 0 && IsEndClear(r))
            {
                endClear.Add(r.Id);
                list.Add(r);
            }
            else if ((r.Kind & DataKind.OneTime) != 0)
            {
                continue;
            }
            else if ((r.Kind & DataKind.Lock) != 0 && endClear.Contains(r.ParentId))
            {
                continue;
            }
            else
            {
                list.Add(r);
            }
        }

        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write(list.Count);
        foreach (var r in list)
        {
            byte kind;
            if ((r.Kind & DataKind.Folder) != 0 || (r.Kind & DataKind.History) != 0)
            {
                kind = C2Folder;
            }
            else
            {
                kind = C2Lock;
            }
            w.Write(kind);
            w.Write((byte)((r.Kind & DataKind.FolderOpen) != 0 ? 1 : 0));
            byte icon = (r.Kind & DataKind.History) != 0 ? C2RirekiIcon : (byte)r.Icon;
            w.Write(icon);
            w.Write(icon); // 未使用 (旧実装はアイコンと同じ値を書いていた)
            w.Write(r.Id);
            w.Write(r.ParentId);
            var t = ToSjisZ(r.Title);
            w.Write(t.Length);
            w.Write(t);
            var d = ToSjisZ(r.Data);
            w.Write(d.Length);
            w.Write(d);
        }
    }

    /// <summary>履歴フォルダ設定 "endclear=yes" の判定 (旧 GetFolderOption)。</summary>
    private static bool IsEndClear(FlatRecord r)
    {
        int v = GetFolderOption(r.Macro, "endclear");
        if (v == -1)
        {
            v = GetFolderOption(r.Data, "endclear");
        }
        return v == 1;
    }

    private static int GetFolderOption(string data, string key)
    {
        data = data.ToLowerInvariant();
        int found = data.IndexOf(key, StringComparison.Ordinal);
        if (found < 0)
        {
            return -1;
        }
        found = data.IndexOf('=', found);
        if (found < 0)
        {
            return -1;
        }
        int end = data.IndexOf('\n', found);
        if (end <= 0)
        {
            end = data.Length;
        }
        var v = data.Substring(found + 1, end - (found + 1)).Trim();
        if (v == "yes")
        {
            return 1;
        }
        if (v == "no")
        {
            return 0;
        }
        if (v == "")
        {
            return -1;
        }
        return int.TryParse(v, out var n) ? n : 0;
    }

}
