using Charu4.Core.Data;

namespace Charu4.UiTests;

/// <summary>テストで使う項目 (MANUAL-TEST.md 1.4 のテストデータの一部)。タイトルは絞り込みで選べるよう英字にする。</summary>
public static class TestData
{
    public const string History = "History";

    /// <summary>ルート: History (履歴フォルダ, Count=20 Lock=yes) と、与えた (タイトル, 本文) の項目。上から順に並ぶ。</summary>
    public static Action<DataTree> Items(params (string Title, string Data)[] items)
    {
        return t =>
        {
            DataItem? last = null;
            foreach (var (title, data) in items.Reverse())
            {
                // Add はアンカーなしだとルートの先頭に入るので、逆順に足す
                last = t.Add(new DataItem { Kind = DataKind.Lock, Title = title, Data = data });
            }
            t.Add(new DataItem { Kind = DataKind.History | DataKind.FolderOpen, Title = History, Macro = "Count=20\r\nLock=yes" });
        };
    }

    public static string Today => DateTime.Now.ToString("yyyy/MM/dd");
}
