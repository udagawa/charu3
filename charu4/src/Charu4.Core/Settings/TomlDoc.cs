using System.Text;
using Tomlyn.Parsing;
using Tomlyn.Syntax;

namespace Charu4.Core.Settings;

/// <summary>
/// TOML 文書 (Charu4.toml)。Tomlyn の構文木を直接書き換えるので、コメント・空白・並びはそのまま残る。
/// 値が変わったときだけ書き換え (<see cref="Changed"/>)、新しいキーはテーブルの末尾、新しいテーブルは文書の末尾に足す。
/// キーは単純なキー (ドット区切りでないもの) だけを扱う。
/// </summary>
public sealed class TomlDoc
{
    private readonly DocumentSyntax _doc;

    /// <summary>構文エラー ("ファイル(行,桁) : error : 内容")。エラーがあるときは書き込まない。</summary>
    public IReadOnlyList<string> Errors { get; }

    public bool HasErrors => Errors.Count > 0;

    /// <summary>読み込んでから内容を変えたか。</summary>
    public bool Changed { get; internal set; }

    /// <summary>保存するときの改行。読み込んだ文書が CRLF なら CRLF (書き足した行も揃える)、それ以外は LF。</summary>
    private readonly string _newline;

    public TomlDoc() : this(SyntaxParser.Parse("", "", true), "\n")
    {
    }

    private TomlDoc(DocumentSyntax doc, string newline)
    {
        _doc = doc;
        _newline = newline;
        Errors = doc.Diagnostics.Where(d => d.Kind == DiagnosticMessageKind.Error).Select(d => d.ToString()).ToList();
    }

    public static TomlDoc Parse(string text, string fileName = "")
    {
        if (text.Length > 0 && text[^1] != '\n')
        {
            text += "\n"; // 末尾にテーブルを足したとき、最後の行とつながらないように
        }
        return new TomlDoc(SyntaxParser.Parse(text, fileName, true), text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
    }

    /// <summary>UTF-8 で読む。ファイルがなければ空の文書。</summary>
    public static TomlDoc Load(string path) =>
        File.Exists(path) ? Parse(File.ReadAllText(path, Encoding.UTF8), Path.GetFileName(path)) : new TomlDoc();

    /// <summary>テーブルの外 (先頭) のキー。</summary>
    public TomlSection Root => new(this, null, _doc.KeyValues);

    /// <summary>テーブルの外 (先頭) の整数キーを設定する。新しく足したときは最初のテーブルとの間に空行を置く。</summary>
    public void SetRoot(string key, int value)
    {
        bool added = !Root.Has(key);
        Root.Set(key, value);
        if (added && _doc.KeyValues.ChildrenCount == 1 && _doc.Tables.ChildrenCount > 0)
        {
            var first = _doc.Tables.GetChild(0)!;
            var lead = new List<SyntaxTrivia> { new(TokenKind.NewLine, "\n") };
            if (first.LeadingTrivia is { } old)
            {
                lead.AddRange(old);
            }
            first.LeadingTrivia = lead;
        }
    }

    /// <summary>[name] のテーブル。なければ null。</summary>
    public TomlSection? Table(string name)
    {
        foreach (var t in _doc.Tables)
        {
            if (t is TableSyntax && NameOf(t) == name)
            {
                return new TomlSection(this, t, t.Items);
            }
        }
        return null;
    }

    /// <summary>[name] のテーブル。なければ文書の末尾に足す。</summary>
    public TomlSection GetOrAddTable(string name)
    {
        if (Table(name) is { } s)
        {
            return s;
        }
        var t = new TableSyntax(MakeKey(name));
        AddTable(_doc.Tables.ChildrenCount, t);
        return new TomlSection(this, t, t.Items);
    }

    /// <summary>[[name]] の配列。</summary>
    public IReadOnlyList<TomlSection> TableArray(string name) =>
        _doc.Tables.Where(t => t is TableArraySyntax && NameOf(t) == name).Select(t => new TomlSection(this, t, t.Items)).ToList();

    /// <summary>
    /// [[name]] の配列を count 個にする。今ある要素は先頭から使い回し (コメントが残る)、余りは消し、足りない分は最後の要素の後ろに足す。
    /// 1 つもないときは after の名前のテーブル ([x] か [[x]]。前にあるものほど優先。どれもなければ文書の末尾) の後ろに足す。
    /// </summary>
    public IReadOnlyList<TomlSection> SetTableArray(string name, int count, params string[] after)
    {
        var existing = _doc.Tables.Where(t => t is TableArraySyntax && NameOf(t) == name).ToList();
        for (int i = existing.Count - 1; i >= count; i--)
        {
            RemoveTable(existing[i]);
            existing.RemoveAt(i);
        }

        int pos;
        if (existing.Count > 0)
        {
            pos = IndexOf(existing[^1]) + 1;
        }
        else
        {
            var anchor = after.Select(a => _doc.Tables.LastOrDefault(t => NameOf(t) == a)).FirstOrDefault(t => t is not null);
            pos = anchor is null ? _doc.Tables.ChildrenCount : IndexOf(anchor) + 1;
        }
        while (existing.Count < count)
        {
            var t = new TableArraySyntax(MakeKey(name));
            AddTable(pos++, t);
            existing.Add(t);
        }
        return existing.Select(t => new TomlSection(this, t, t.Items)).ToList();
    }

    public override string ToString() => _doc.ToString();

    /// <summary>UTF-8 (BOM なし) で保存。改行は読み込んだ文書に揃える。一時ファイル経由で置き換える。</summary>
    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, ToString().ReplaceLineEndings(_newline), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
        Changed = false;
    }

    // ------------------------------------------------------------

    private int IndexOf(TableSyntaxBase t)
    {
        for (int i = 0; i < _doc.Tables.ChildrenCount; i++)
        {
            if (ReferenceEquals(_doc.Tables.GetChild(i), t))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>テーブルを pos に入れる (SyntaxList に Insert がないので、後ろを外して付け直す)。前に空行を 1 つ置く。</summary>
    private void AddTable(int pos, TableSyntaxBase t)
    {
        if (_doc.Tables.ChildrenCount > 0 || _doc.KeyValues.ChildrenCount > 0)
        {
            t.LeadingTrivia = new List<SyntaxTrivia> { new(TokenKind.NewLine, "\n") };
        }
        if (pos < _doc.Tables.ChildrenCount)
        {
            // 直前の行末に付いているコメント・空行は pos のテーブルの前置きなので、そちらへ移す
            var prevEol = pos > 0 ? LastEol(_doc.Tables.GetChild(pos - 1)!)
                : _doc.KeyValues.ChildrenCount > 0 ? _doc.KeyValues.GetChild(_doc.KeyValues.ChildrenCount - 1)!.EndOfLineToken : null;
            if (prevEol?.TrailingTrivia is { Count: > 0 } trailing)
            {
                var next = _doc.Tables.GetChild(pos)!;
                var lead = new List<SyntaxTrivia>(trailing);
                if (next.LeadingTrivia is { } old)
                {
                    lead.AddRange(old);
                }
                next.LeadingTrivia = lead;
                prevEol.TrailingTrivia = null;
            }
        }
        var tail = new List<TableSyntaxBase>();
        while (_doc.Tables.ChildrenCount > pos)
        {
            tail.Add(_doc.Tables.GetChild(pos)!);
            _doc.Tables.RemoveChildAt(pos);
        }
        _doc.Tables.Add(t);
        foreach (var x in tail)
        {
            _doc.Tables.Add(x);
        }
        Changed = true;
    }

    /// <summary>
    /// テーブルを消す。最後の行に付いているコメント・空行は次のテーブルの前置きなので、次のテーブルへ移す。
    /// </summary>
    private void RemoveTable(TableSyntaxBase t)
    {
        int i = IndexOf(t);
        var trailing = LastEol(t)?.TrailingTrivia;
        _doc.Tables.RemoveChildAt(i);
        if (trailing is { Count: > 0 } && i < _doc.Tables.ChildrenCount)
        {
            var next = _doc.Tables.GetChild(i)!;
            var lead = new List<SyntaxTrivia>(trailing);
            if (next.LeadingTrivia is { } old)
            {
                lead.AddRange(old);
            }
            next.LeadingTrivia = lead;
        }
        Changed = true;
    }

    /// <summary>"a.b" をドット区切りのキーにする (TableSyntax(string) は "a.b" を 1 つのキーとして引用符で囲むため)。</summary>
    private static KeySyntax MakeKey(string name)
    {
        var parts = name.Split('.');
        var key = new KeySyntax(parts[0]);
        foreach (var p in parts.Skip(1))
        {
            key.DotKeys.Add(new DottedKeyItemSyntax(p));
        }
        return key;
    }

    private static SyntaxToken? LastEol(TableSyntaxBase t) =>
        t.Items.ChildrenCount > 0 ? t.Items.GetChild(t.Items.ChildrenCount - 1)!.EndOfLineToken : t.EndOfLineToken;

    private static string? NameOf(TableSyntaxBase t) => t.Name is { } k ? KeyName(k, allowDotted: true) : null;

    /// <summary>キーの名前。ドット区切りは allowDotted のときだけ "a.b" で返す (それ以外は null)。</summary>
    internal static string? KeyName(KeySyntax? key, bool allowDotted = false)
    {
        if (key?.Key is not { } first || PartName(first) is not { } name)
        {
            return null;
        }
        if (key.DotKeys.ChildrenCount == 0)
        {
            return name;
        }
        if (!allowDotted)
        {
            return null;
        }
        var sb = new StringBuilder(name);
        foreach (var d in key.DotKeys)
        {
            if (d.Key is not { } part || PartName(part) is not { } p)
            {
                return null;
            }
            sb.Append('.').Append(p);
        }
        return sb.ToString();
    }

    private static string? PartName(SyntaxNode n) => n switch
    {
        BareKeySyntax b => b.Key?.Text,
        StringValueSyntax s when s.Value?.Contains('.') != true => s.Value, // "a.b" はドット区切りと区別する
        _ => null,
    };
}

/// <summary>TOML のテーブル (またはテーブルの外) のキーと値。</summary>
public sealed class TomlSection
{
    private readonly TomlDoc _owner;
    private readonly TableSyntaxBase? _table;
    private readonly SyntaxList<KeyValueSyntax> _items;

    internal TomlSection(TomlDoc owner, TableSyntaxBase? table, SyntaxList<KeyValueSyntax> items)
    {
        _owner = owner;
        _table = table;
        _items = items;
    }

    private KeyValueSyntax? Find(string key)
    {
        foreach (var kv in _items)
        {
            if (TomlDoc.KeyName(kv.Key) == key)
            {
                return kv;
            }
        }
        return null;
    }

    public bool Has(string key) => Find(key) is not null;

    /// <summary>文字列の値。キーがない・文字列でないときは null。</summary>
    public string? GetString(string key) => Find(key)?.Value is StringValueSyntax s ? s.Value : null;

    public string GetString(string key, string def) => GetString(key) ?? def;

    public int GetInt(string key, int def) =>
        Find(key)?.Value is IntegerValueSyntax i ? (int)Math.Clamp(i.Value, int.MinValue, int.MaxValue) : def;

    public bool GetBool(string key, bool def) => Find(key)?.Value is BooleanValueSyntax b ? b.Value : def;

    public void Set(string key, string value)
    {
        if (Find(key)?.Value is StringValueSyntax s && s.Value?.Replace("\r\n", "\n") == value.Replace("\r\n", "\n"))
        {
            return;
        }
        Put(key, MakeString(value));
    }

    public void Set(string key, int value)
    {
        if (Find(key)?.Value is IntegerValueSyntax i && i.Value == value)
        {
            return;
        }
        Put(key, new IntegerValueSyntax(value));
    }

    public void Set(string key, bool value)
    {
        if (Find(key)?.Value is BooleanValueSyntax b && b.Value == value)
        {
            return;
        }
        Put(key, new BooleanValueSyntax(value));
    }

    public void Remove(string key)
    {
        if (Find(key) is { } kv)
        {
            _items.RemoveChild(kv);
            _owner.Changed = true;
        }
    }

    private void Put(string key, ValueSyntax value)
    {
        _owner.Changed = true;
        if (Find(key) is { } kv)
        {
            // 値の後ろの空白・行末コメントは残す
            if (TokenOf(kv.Value) is { } oldTok && TokenOf(value) is { } newTok)
            {
                newTok.LeadingTrivia = oldTok.LeadingTrivia;
                newTok.TrailingTrivia = oldTok.TrailingTrivia;
            }
            kv.Value = value;
            return;
        }

        var nkv = new KeyValueSyntax(key, value);
        // 直前の行末に付いているコメント・空行は次のテーブルの前置きなので、新しい行の後ろへ移す
        var prevEol = _items.ChildrenCount > 0 ? _items.GetChild(_items.ChildrenCount - 1)!.EndOfLineToken : _table?.EndOfLineToken;
        if (prevEol?.TrailingTrivia is { Count: > 0 } trailing && nkv.EndOfLineToken is { } eol)
        {
            eol.TrailingTrivia = trailing;
            prevEol.TrailingTrivia = null;
        }
        _items.Add(nkv);
    }

    private static SyntaxToken? TokenOf(ValueSyntax? v) => v switch
    {
        StringValueSyntax s => s.Token,
        IntegerValueSyntax i => i.Token,
        BooleanValueSyntax b => b.Token,
        FloatValueSyntax f => f.Token,
        DateTimeValueSyntax d => d.Token,
        _ => null,
    };

    /// <summary>
    /// 文字列の値。改行を含むなら '''…''' (複数行)、\ や " を含むなら '…' (エスケープなしで読めるように)、それ以外は "…"。
    /// 改行は LF にする。
    /// </summary>
    private static StringValueSyntax MakeString(string value)
    {
        var v = new StringValueSyntax(value);
        var lf = value.Replace("\r\n", "\n");
        bool literalOk = !lf.Any(c => char.IsControl(c) && c != '\n' && c != '\t');
        if (lf.Contains('\n'))
        {
            if (literalOk && !lf.Contains("'''") && !lf.EndsWith('\''))
            {
                v.Token = new SyntaxToken(TokenKind.StringLiteralMulti, "'''\n" + lf + "'''");
            }
        }
        else if (literalOk && !lf.Contains('\'') && !lf.Contains('\t') && (lf.Contains('\\') || lf.Contains('"')))
        {
            v.Token = new SyntaxToken(TokenKind.StringLiteral, "'" + lf + "'");
        }
        return v;
    }
}
