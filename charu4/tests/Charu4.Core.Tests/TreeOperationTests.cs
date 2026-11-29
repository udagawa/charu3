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
    public void HistoryFolder_KeepsCount()
    {
        var t = NewTree();
        var h = Hist(t, "Count=3");
        foreach (var s in new[] { "one", "two", "three", "four" })
        {
            t.AddToHistoryFolders(s);
        }

        Assert.Equal(new[] { "four", "three", "two" }, h.Children.Select(c => c.Data));
        Assert.All(h.Children, c => Assert.True(c.IsOneTime));
        Assert.Equal("four", h.Children[0].Title);
    }

    [Fact]
    public void HistoryFolder_Lock_AndDuplicateMoves()
    {
        var t = NewTree();
        var h = Hist(t, "count=10\nlock=yes");
        t.AddToHistoryFolders("x");
        t.AddToHistoryFolders("x");
        Assert.Single(h.Children);
        Assert.True(h.Children[0].IsLock);
    }

    [Fact]
    public void HistoryFolder_DuplicateMovesToTop_KeepsLock()
    {
        var t = NewTree();
        var h = Hist(t, "count=10");
        foreach (var s in new[] { "a", "b", "c" })
        {
            t.AddToHistoryFolders(s);
        }
        h.Children.Single(c => c.Data == "a").Kind = DataKind.Lock;
        t.AddToHistoryFolders("a");
        Assert.Equal(new[] { "a", "c", "b" }, h.Children.Select(c => c.Data));
        Assert.True(h.Children[0].IsLock);
    }

    [Fact]
    public void HistoryFolder_DuplicationMoveNo_KeepsDuplicates()
    {
        var t = NewTree();
        var h = Hist(t, "count=10\nduplicationmove=no");
        t.AddToHistoryFolders("a");
        t.AddToHistoryFolders("b");
        t.AddToHistoryFolders("a");
        Assert.Equal(new[] { "a", "b", "a" }, h.Children.Select(c => c.Data));
    }

    [Fact]
    public void OneTime_Fifo_AndClear()
    {
        var t = NewTree();
        t.AddStock("first");
        t.AddStock("second");
        Assert.Equal("first", t.GetOneTimeItem()!.Data);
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
    public void HotKeyItems_FindsNested()
    {
        var t = NewTree();
        var f = t.AddFolder(null, "folder");
        var x = t.Add(new DataItem { Kind = DataKind.Lock, Title = "apple pie", Data = "sweet" }, f, true);
        var y = t.Add(new DataItem { Kind = DataKind.Lock, Title = "banana", Data = "yellow fruit", Macro = "hotkey=ctrl+1" }, x);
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
