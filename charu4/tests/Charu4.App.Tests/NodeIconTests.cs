using System.Windows;
using Charu4.Core.Data;
using Charu4.Views;

namespace Charu4.App.Tests;

/// <summary>ツリーのアイコン: 貼り付けると消えるワンタイム項目だけ見分けられるようにする (MENU-04)。</summary>
public class NodeIconTests
{
    [Theory]
    [InlineData(DataKind.Lock, IconKind.Default, "", Visibility.Collapsed)] // 絵は IconImage
    [InlineData(DataKind.OneTime, IconKind.Default, "", Visibility.Visible)]
    [InlineData(DataKind.OneTime, IconKind.Date, "", Visibility.Visible)] // 種類別のアイコンより優先
    [InlineData(DataKind.History, IconKind.Default, "\uE81C", Visibility.Collapsed)]
    public void Icon(DataKind kind, IconKind icon, string glyph, Visibility mark)
    {
        var node = Node(kind, icon);
        Assert.Equal(glyph, node.Glyph);
        Assert.Equal(mark, node.OneTimeMarkVisibility);
    }

    /// <summary>項目は種類ごとに別の絵。大きさはそろえる。</summary>
    [Fact]
    public void IconImage_DiffersByKind()
    {
        IconKind[] kinds =
        [
            IconKind.Default, IconKind.Image,
            IconKind.Date, IconKind.Exe, IconKind.Relate, IconKind.Select,
            IconKind.Clip, IconKind.Plugin, IconKind.Key, IconKind.CSharp,
        ];

        var images = kinds.Select(m => Node(DataKind.Lock, m).IconImage).ToList();

        Assert.All(images, i =>
        {
            Assert.NotNull(i);
            Assert.Equal(14, i.Width, 3);
            Assert.Equal(14, i.Height, 3);
        });
        Assert.Equal(kinds.Length, images.Distinct().Count());
    }

    [Theory]
    [InlineData(DataKind.OneTime, IconKind.Date)] // 点線の書類を優先
    [InlineData(DataKind.Folder, IconKind.Date)]
    public void IconImage_NoneForOthers(DataKind kind, IconKind icon)
    {
        Assert.Null(Node(kind, icon).IconImage);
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
        Assert.Contains(nameof(NodeViewModel.IconImage), changed);
        Assert.Equal(Visibility.Collapsed, node.OneTimeMarkVisibility);
        Assert.NotNull(node.IconImage);
    }

    private static NodeViewModel Node(DataKind kind, IconKind icon)
    {
        return new NodeViewModel(new DataItem { Title = "t", Kind = kind, Icon = icon }, null, new PopupVisual());
    }
}
