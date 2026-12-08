using Charu4.Core.Data;

namespace Charu4.UiTests;

/// <summary>テストで使う項目 (MANUAL-TEST.md 1.4 のテストデータの一部)。タイトルは絞り込みで選べるよう英字にする。</summary>
public static class TestData
{
    public const string History = "History";

    /// <summary>ルート: History (履歴フォルダ, Count=20 Lock=yes) と、与えた (タイトル, 本文) の項目。上から順に並ぶ。</summary>
    public static Action<DataTree> Items(params (string Title, string Data)[] items)
    {
        return Build(b =>
        {
            b.HistoryFolder();
            foreach (var (title, data) in items)
            {
                b.Item(title, data);
            }
        });
    }

    /// <summary>ビルダーで上から順に項目を作る。</summary>
    public static Action<DataTree> Build(Action<SeedBuilder> build)
    {
        return t => build(new SeedBuilder(t, null));
    }

    public static string Today => DateTime.Now.ToString("yyyy/MM/dd");
}

/// <summary>1 つのフォルダ (null ならルート) に、上から順に項目を足す。</summary>
public sealed class SeedBuilder(DataTree tree, DataItem? parent)
{
    private DataItem? _last;

    public DataItem Item(string title, string data, string macro = "", DataKind kind = DataKind.Lock)
    {
        return Add(new DataItem { Kind = kind, Title = title, Data = data, Macro = macro });
    }

    public DataItem Folder(string title, string macro = "", Action<SeedBuilder>? children = null, bool open = true)
    {
        var f = Add(new DataItem { Kind = DataKind.Folder | (open ? DataKind.FolderOpen : 0), Title = title, Macro = macro });
        children?.Invoke(new SeedBuilder(tree, f));
        return f;
    }

    /// <summary>History (履歴フォルダ)。</summary>
    public DataItem HistoryFolder(string macro = "Count=20\r\nLock=yes", Action<SeedBuilder>? children = null)
    {
        var f = Add(new DataItem { Kind = DataKind.History | DataKind.FolderOpen, Title = TestData.History, Macro = macro });
        children?.Invoke(new SeedBuilder(tree, f));
        return f;
    }

    private DataItem Add(DataItem item)
    {
        // Add はアンカーなしだとルートの先頭、asChild だとフォルダの先頭に入るので、2 件目からは直前の項目をアンカーにする
        _last = _last is not null ? tree.Add(item, _last)
            : parent is not null ? tree.Add(item, parent, asChild: true)
            : tree.Add(item);
        return _last;
    }
}
