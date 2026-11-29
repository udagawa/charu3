using Charu4.Core.Data;

namespace Charu4.Core.Tests;

public class TreeOperationTests
{
    private static DataTree NewTree() => new() { Clock = () => new DateTime(2024, 1, 1) };

    private static DataItem Hist(DataTree t, string macro) =>
        t.Add(new DataItem { Kind = DataKind.History, Title = "履歴", Macro = macro });

    [Fact]
    public void Add_PositionsLikeCharu3()
    {
        var t = NewTree();
        var a = t.Add(new DataItem { Kind = DataKind.Lock, Data = "a" });
        var b = t.Add(new DataItem { Kind = DataKind.Lock, Data = "b" });        // ルート先頭
        Assert.Equal(new[] { b, a }, t.Roots);
        var f = t.AddFolder(a, "F");                                            // a の直後
        Assert.Equal(new[] { b, a, f }, t.Roots);
        var c = t.Add(new DataItem { Kind = DataKind.Lock, Data = "c" }, f, asChild: true);
        var d = t.Add(new DataItem { Kind = DataKind.Lock, Data = "d" }, f, asChild: true);
        Assert.Equal(new[] { d, c }, f.Children);
        Assert.Equal("c", c.Title);
        Assert.NotEqual(c.Id, d.Id);
    }

    [Fact]
    public void HistoryFolder_KeepsCountAndNumbers()
    {
        var t = NewTree();
        var h = Hist(t, "Count=3\r\nNumber=yes");
        int rec = 0;
        foreach (var s in new[] { "one", "two", "three", "four" })
        {
            t.AddToHistoryFolders(s, "", ref rec);
        }

        Assert.Equal(new[] { "four", "three", "two" }, h.Children.Select(c => c.Data));
        Assert.All(h.Children, c => Assert.True(c.IsOneTime));
        Assert.Equal("03 : four", h.Children[0].Title);
    }

    [Fact]
    public void HistoryFolder_DuplicationCheckAndLock()
    {
        var t = NewTree();
        var h = Hist(t, "count=10\nlock=yes\nduplicationcheck=yes");
        int rec = 0;
        t.AddToHistoryFolders("x", "", ref rec);
        t.AddToHistoryFolders("x", "x", ref rec);
        Assert.Single(h.Children);
        Assert.True(h.Children[0].IsLock);
    }

    [Fact]
    public void HistoryFolder_DuplicateMovesToTop_KeepsLock()
    {
        var t = NewTree();
        var h = Hist(t, "count=10");
        int rec = 0;
        foreach (var s in new[] { "a", "b", "c" })
        {
            t.AddToHistoryFolders(s, "", ref rec);
        }
        h.Children.Single(c => c.Data == "a").Kind = DataKind.Lock;
        t.AddToHistoryFolders("a", "c", ref rec);
        Assert.Equal(new[] { "a", "c", "b" }, h.Children.Select(c => c.Data));
        Assert.True(h.Children[0].IsLock);
    }

    [Fact]
    public void HistoryFolder_DuplicationMoveNo_KeepsDuplicates()
    {
        var t = NewTree();
        var h = Hist(t, "count=10\nduplicationmove=no");
        int rec = 0;
        t.AddToHistoryFolders("a", "", ref rec);
        t.AddToHistoryFolders("b", "a", ref rec);
        t.AddToHistoryFolders("a", "b", ref rec);
        Assert.Equal(new[] { "a", "b", "a" }, h.Children.Select(c => c.Data));
    }

    [Fact]
    public void HistoryFolder_DuplicateInClassFolder_RemovesEmptyFolder()
    {
        var t = NewTree();
        var h = Hist(t, "count=100\nclasshistory=1");
        int rec = 0;
        t.AddToHistoryFolders("x", "", ref rec);
        t.AddToHistoryFolders("y", "x", ref rec);   // x は階層フォルダへ
        Assert.Single(h.Children, c => c.IsFolder);
        t.AddToHistoryFolders("x", "y", ref rec);   // 階層フォルダの x を消して先頭へ
        Assert.Equal("x", h.Children.First(c => c.IsData).Data);
        Assert.Equal(1, DataTree.Walk(h.Children).Count(c => c.Data == "x"));
    }

    [Fact]
    public void HistoryFolder_ClassHistory()
    {
        var t = NewTree();
        var h = Hist(t, "count=100\nclasshistory=2");
        int rec = 0;
        for (int i = 1; i <= 6; i++)
        {
            t.AddToHistoryFolders($"t{i}", "", ref rec);
        }
        // 直下にはデータ 2 件 + 階層フォルダ
        Assert.Equal(new[] { "t6", "t5" }, h.Children.Where(c => c.IsData).Select(c => c.Data));
        var folders = h.Children.Where(c => c.IsFolder).ToList();
        Assert.Equal(2, folders.Count);
        Assert.Equal(new[] { "t4", "t3" }, folders[0].Children.Select(c => c.Data));
        Assert.Equal(new[] { "t2", "t1" }, folders[1].Children.Select(c => c.Data));
    }

    [Fact]
    public void OneTime_FifoLifo_AndClear()
    {
        var t = NewTree();
        t.AddStock("first");
        t.AddStock("second");
        Assert.Equal("first", t.GetOneTimeItem(1)!.Data);
        Assert.Equal("second", t.GetOneTimeItem(2)!.Data);
        t.ClearOneTime(lockInstead: true);
        Assert.All(t.Roots, r => Assert.True(r.IsLock));
        t.AddStock("third");
        t.ClearOneTime();
        Assert.Equal(2, t.Roots.Count);
    }

    [Fact]
    public void MoveByDrop_IntoEmptyFolder_AfterItem_AndRejectsDescendant()
    {
        var t = NewTree();
        var f = t.AddFolder(null, "F");
        var g = t.AddFolder(f, "G", asChild: true);
        var a = t.Add(new DataItem { Kind = DataKind.Lock, Data = "a" });
        Assert.True(t.MoveByDrop(a, g));
        Assert.Same(g, a.Parent);
        Assert.False(t.MoveByDrop(f, g));
        var b = t.Add(new DataItem { Kind = DataKind.Lock, Data = "b" });
        Assert.True(t.MoveByDrop(b, g)); // g は空でない → g の直後
        Assert.Same(f, b.Parent);
        Assert.Equal(new[] { g, b }, f.Children);
    }

    [Fact]
    public void Search_AndQuickAccess_WrapAround()
    {
        var t = NewTree();
        var f = t.AddFolder(null, "folder");
        var x = t.Add(new DataItem { Kind = DataKind.Lock, Title = "apple pie", Data = "sweet" }, f, true);
        var y = t.Add(new DataItem { Kind = DataKind.Lock, Title = "banana", Data = "yellow fruit", Macro = "hotkey=ctrl+1" }, x);
        Assert.Same(y, t.Search(SearchKind.Text, SearchLogic.And, "yellow　fruit", null));
        Assert.Same(x, t.Search(SearchKind.All, SearchLogic.Or, "zzz pie", y));
        Assert.Same(y, t.Search(SearchKind.Text, SearchLogic.And, "hotkey", x));
        Assert.Null(t.Search(SearchKind.Title, SearchLogic.And, "nothing", x));
        Assert.Same(x, t.SearchTitlePrefix(y, "APP", ignoreCase: true));
        Assert.Null(t.SearchTitlePrefix(y, "APP", ignoreCase: false));
        Assert.Single(t.HotKeyItems());
    }

    [Fact]
    public void OptionInheritance_AndPasteCopy()
    {
        var t = NewTree();
        var f = t.AddFolder(null, "F");
        f.Macro = "move=yes\r\nmacro=no";
        var a = t.Add(new DataItem { Kind = DataKind.Lock, Data = "a" }, f, true);
        Assert.Same(f, DataTree.FindOptionOwner(a, DataOptions.Move));
        Assert.Equal("no", DataTree.GetInheritedOption(a, DataOptions.Macro));
        var copy = t.PasteCopy(f, f);
        Assert.NotEqual(f.Id, copy.Id);
        Assert.NotEqual(a.Id, copy.Children[0].Id);
        Assert.Equal(4, t.All().Select(i => i.Id).Distinct().Count());
    }

    [Theory]
    [InlineData("  hello\r\n　world\t!  ", "helloworld !")]
    [InlineData("abcdefghij", "abcde")]
    public void MakeTitle(string src, string expected) =>
        Assert.Equal(expected, DataTree.MakeTitle(src, src.StartsWith("abc") ? 5 : 32));

    [Theory]
    [InlineData("<charuMACRO>$Y</charuMACRO>", IconKind.Date)]
    [InlineData("<charuMACRO>$SEL</charuMACRO>", IconKind.Select)]
    [InlineData("<charuMACRO_KEY>enter</charuMACRO_KEY>", IconKind.Key)]
    [InlineData("<charuCS>1+1</charuCS>", IconKind.CSharp)]
    [InlineData("plain $Y", IconKind.Default)]
    public void DecideIcon(string data, IconKind icon) => Assert.Equal(icon, DataTree.DecideIcon(data));

    [Fact]
    public void Undo_RestoresDeletedItemsInPlace()
    {
        var t = NewTree();
        var f = t.AddFolder(null, "F");
        var a = t.Add(new DataItem { Title = "a" }, f, asChild: true);
        var b = t.Add(new DataItem { Title = "b" }, a);
        var c = t.Add(new DataItem { Title = "c" }, b);
        Assert.Equal(new[] { "a", "b", "c" }, f.Children.Select(x => x.Title));
        Assert.False(t.CanUndo);

        t.DeleteUndoable(b);
        Assert.Equal(new[] { "a", "c" }, f.Children.Select(x => x.Title));
        Assert.Same(b, t.Undo());
        Assert.Equal(new[] { "a", "b", "c" }, f.Children.Select(x => x.Title));
        Assert.Same(f, b.Parent);

        t.ClearFolderUndoable(f);
        Assert.Empty(f.Children);
        t.Undo();
        Assert.Equal(new[] { "a", "b", "c" }, f.Children.Select(x => x.Title));
        Assert.False(t.CanUndo);
        Assert.Null(t.Undo());
    }

    [Fact]
    public void Undo_ParentGone_RestoresToRoot()
    {
        var t = NewTree();
        var f = t.AddFolder(null, "F");
        var a = t.Add(new DataItem { Title = "a" }, f, asChild: true);
        t.DeleteUndoable(a);
        t.Delete(f); // 親は元に戻せない削除 (履歴の整理など)
        t.Undo();
        Assert.Same(a, t.Roots.Last());
        Assert.Null(a.Parent);
    }
}
