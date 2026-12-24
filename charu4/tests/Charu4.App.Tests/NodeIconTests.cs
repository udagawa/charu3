using System.Windows;
using Charu4.Core.Data;
using Charu4.Views;

namespace Charu4.App.Tests;

/// <summary>ツリーのアイコン: 貼り付けると消えるワンタイム項目だけ見分けられるようにする (MENU-04)。</summary>
public class NodeIconTests
{
    private const string Page = "\uE7C3";
    private const string Calendar = "\uE787";

    [Theory]
    [InlineData(DataKind.Lock, IconKind.Default, Page, Visibility.Collapsed)]
    [InlineData(DataKind.Lock, IconKind.Date, Calendar, Visibility.Collapsed)]
    [InlineData(DataKind.OneTime, IconKind.Default, "", Visibility.Visible)]
    [InlineData(DataKind.OneTime, IconKind.Date, "", Visibility.Visible)] // 種類別のアイコンより優先
    [InlineData(DataKind.History, IconKind.Default, "\uE81C", Visibility.Collapsed)]
    public void Icon(DataKind kind, IconKind icon, string glyph, Visibility mark)
    {
        var node = Node(kind, icon);
        Assert.Equal(glyph, node.Glyph);
        Assert.Equal(mark, node.OneTimeMarkVisibility);
    }

    /// <summary>ロックしたとき、点線の書類が残らない。</summary>
    [Fact]
    public void Refresh_AfterLock_UpdatesMark()
    {
        var node = Node(DataKind.OneTime, IconKind.Default);
        var changed = new List<string?>();
        node.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        node.Item.Kind = DataKind.Lock;
        node.Refresh();

        Assert.Contains(nameof(NodeViewModel.OneTimeMarkVisibility), changed);
        Assert.Contains(nameof(NodeViewModel.Glyph), changed);
        Assert.Equal(Visibility.Collapsed, node.OneTimeMarkVisibility);
        Assert.Equal(Page, node.Glyph);
    }

    private static NodeViewModel Node(DataKind kind, IconKind icon)
    {
        return new NodeViewModel(new DataItem { Title = "t", Kind = kind, Icon = icon }, null, new PopupVisual());
    }
}
