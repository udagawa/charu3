using System.Globalization;
using Charu4.Core.Data;
using static Charu4.Migrate.Formats.LegacyFormatUtil;

namespace Charu4.Migrate.Formats;

/// <summary>
/// QTClip の定型文テキスト (旧 RW_QTClip.dll、読み込みのみ)。
/// <code>
/// &gt;フォルダ名 / &lt; (フォルダ終わり) / *C 履歴 / - セパレーター / *E... マクロ項目 / *T *P (無視) /
/// *xy... (1 文字ずつの項目) / タイトル[TAB]データ / タブで始まる行は無視
/// </code>
/// </summary>
public sealed class QTClipFormat : IDataFormatPlugin
{
    public string FormatName => "QTClip";
    public string Extension => "txt";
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
        var folders = new Stack<int>();
        foreach (var raw in ReadLines(path))
        {
            var text = raw.TrimEnd();
            int parent = folders.Count == 0 ? Root : folders.Peek();
            if (text.StartsWith('\t'))
            {
                continue;
            }
            if (text.StartsWith('>'))
            {
                // フォルダ
                int id = nextId++;
                result.Add(Rec(id, parent, DataKind.Folder, text[1..], ""));
                folders.Push(id);
            }
            else if (text.StartsWith('<'))
            {
                // フォルダ終わり
                if (folders.Count > 0)
                {
                    folders.Pop();
                }
            }
            else if (text.StartsWith("*C", StringComparison.Ordinal))
            {
                // 履歴フォルダ (常にルート)
                result.Add(Rec(nextId++, Root, DataKind.History, text.Replace("\t", ""), "", "count=100\r\n"));
            }
            else if (text == "-")
            {
                result.Add(Rec(nextId++, parent, DataKind.Lock, SeparatorTitle, ""));
            }
            else if (text.StartsWith("*E", StringComparison.Ordinal))
            {
                result.Add(Rec(nextId++, parent, DataKind.Lock, text, text.Replace("\\n", "\n")));
            }
            else if (text.StartsWith("*T", StringComparison.Ordinal) || text.StartsWith("*P", StringComparison.Ordinal))
            {
                continue; // 無視
            }
            else if (text.StartsWith('*'))
            {
                // まとめて項目: 3 文字目以降の 1 文字ずつを項目にする (行末の空白も含む)
                if (raw.Length < 2)
                {
                    continue;
                }
                var chars = raw[2..];
                for (int i = 0; i < chars.Length; i++)
                {
                    int len = char.IsHighSurrogate(chars[i]) && i + 1 < chars.Length ? 2 : 1;
                    var c = chars.Substring(i, len);
                    i += len - 1;
                    result.Add(Rec(nextId++, parent, DataKind.Lock, c, c));
                }
            }
            else if (text != "")
            {
                var (title, data) = ConvQTString(text);
                result.Add(Rec(nextId++, parent, DataKind.Lock, title, data));
            }
        }
        return result;
    }

    /// <summary>"タイトル[TAB]データ" を分解 (タブが先頭以外に無ければタイトル=データ)。</summary>
    private static (string Title, string Data) ConvQTString(string s)
    {
        int tab = s.IndexOf('\t');
        if (tab > 0)
        {
            var data = s[(tab + 1)..].Replace("\t", "");
            return (s[..tab], Unescape(data));
        }
        return (s, s);
    }

    public void Write(string path, IReadOnlyList<FlatRecord> records)
        => throw new NotSupportedException("QTClip 形式の書き込みには対応していません");
}
