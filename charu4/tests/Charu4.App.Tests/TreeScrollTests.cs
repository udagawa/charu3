using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Charu4.Views;

namespace Charu4.App.Tests;

/// <summary>ツリーの選択を動かしたときのスクロール (POP-28)。画面の外に、フォーカスを取らないウィンドウを出して確かめる。</summary>
[Collection(DesktopCollection.Name)]
public class TreeScrollTests
{
    [Theory]
    [InlineData(20, 1000, 300, 0)] // 長いタイトルでも左端のまま
    [InlineData(20, 50, 300, 0)]
    [InlineData(290, 1000, 300, 110)] // 階層が深いときは、先頭から MinVisible 分だけ見せる
    [InlineData(290, 40, 300, 30)] // 短いタイトルは全体
    [InlineData(200, 1000, 80, 200)] // 幅がとても狭い
    public void OffsetFor(double left, double width, double viewport, double expected)
    {
        Assert.Equal(expected, TreeScroll.OffsetFor(left, width, viewport));
    }

    [DesktopFact]
    public void LongTitle_KeepsLeft_ButScrollsVertically()
    {
        Run(fluent: false, keepLeft: true, AssertKeepsLeft);
    }

    [DesktopFact]
    public void LongTitle_KeepsLeft_Fluent()
    {
        Run(fluent: true, keepLeft: true, AssertKeepsLeft);
    }

    /// <summary>KeepLeft がないと右にスクロールする (このテストの作りで問題を再現できていることの確認)。</summary>
    [DesktopFact]
    public void WithoutKeepLeft_ScrollsRight()
    {
        Run(fluent: true, keepLeft: false, (folder, scroll) =>
        {
            Assert.Equal(0, scroll.HorizontalOffset);
            Show(folder, 30);
            Assert.True(scroll.HorizontalOffset > 0, $"横 {scroll.HorizontalOffset}");
        });
    }

    private static void AssertKeepsLeft(TreeViewItem folder, ScrollViewer scroll)
    {
        Assert.True(scroll.ScrollableWidth > 0, "横にスクロールできる内容になっていません");

        // 下の方の長い項目へ: 縦だけ動く
        Show(folder, 30);
        Assert.Equal(0, scroll.HorizontalOffset);
        Assert.True(scroll.VerticalOffset > 0, "縦にスクロールしていません");

        // 手で右に動かしていても、次に選んだ項目で左端に戻る
        scroll.ScrollToHorizontalOffset(100);
        scroll.UpdateLayout();
        Assert.Equal(100, scroll.HorizontalOffset);
        Show(folder, 0);
        Assert.Equal(0, scroll.HorizontalOffset);
    }

    private static void Show(TreeViewItem folder, int index)
    {
        ((TreeViewItem)folder.Items[index]!).BringIntoView();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static void Run(bool fluent, bool keepLeft, Action<TreeViewItem, ScrollViewer> test)
    {
        using var ui = new UiThread();
        ui.Invoke(() =>
        {
            var tree = new TreeView();
            var folder = new TreeViewItem { Header = "folder", IsExpanded = true };
            TreeScroll.SetKeepLeft(folder, keepLeft);
            for (int i = 0; i < 40; i++)
            {
                var item = new TreeViewItem { Header = $"{i} " + new string('W', 100) };
                TreeScroll.SetKeepLeft(item, keepLeft);
                folder.Items.Add(item);
            }
            tree.Items.Add(folder);
            var window = new Window
            {
                Content = tree, Width = 300, Height = 300, Left = -10000, Top = -10000,
                WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false,
            };
            if (fluent)
            {
                window.ThemeMode = ThemeMode.Light;
            }
            window.Show();
            try
            {
                window.UpdateLayout();
                test(folder, FindScroll(tree)!);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static ScrollViewer? FindScroll(DependencyObject d)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if ((c as ScrollViewer ?? FindScroll(c)) is { } s)
            {
                return s;
            }
        }
        return null;
    }
}
