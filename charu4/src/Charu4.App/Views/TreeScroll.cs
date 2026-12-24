using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Charu4.Views;

/// <summary>
/// ツリーの選択を動かしたときの横スクロールを抑える。WPF は項目の見出し全体を見せようとするので、タイトルが
/// ポップアップの幅より長いと右にスクロールし、階層やタイトルの先頭が見えなくなる。
/// TreeViewItem のスタイルで KeepLeft を True にすると、縦だけスクロールし、横は左端に保つ。
/// </summary>
public static class TreeScroll
{
    /// <summary>階層が深くて左端のままでは見えないときに、項目の先頭からこの幅までは見せる。</summary>
    internal const double MinVisible = 120;

    public static readonly DependencyProperty KeepLeftProperty = DependencyProperty.RegisterAttached(
        "KeepLeft", typeof(bool), typeof(TreeScroll), new PropertyMetadata(false, OnKeepLeftChanged));

    private static bool _forwarding;

    public static bool GetKeepLeft(DependencyObject d) => (bool)d.GetValue(KeepLeftProperty);

    public static void SetKeepLeft(DependencyObject d, bool value) => d.SetValue(KeepLeftProperty, value);

    private static void OnKeepLeftChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TreeViewItem item)
        {
            return;
        }
        item.RequestBringIntoView -= Item_RequestBringIntoView;
        if ((bool)e.NewValue)
        {
            item.RequestBringIntoView += Item_RequestBringIntoView;
        }
    }

    /// <summary>横スクロールの位置。項目の先頭が見えるなら 0 (左端)。</summary>
    internal static double OffsetFor(double itemLeft, double itemWidth, double viewportWidth)
    {
        double show = Math.Min(Math.Min(itemWidth, MinVisible), viewportWidth);
        return Math.Max(0, itemLeft + show - viewportWidth);
    }

    /// <summary>見せる範囲の横方向だけを差し替えて、ScrollViewer に渡し直す。</summary>
    private static void Item_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        if (_forwarding || e.TargetObject is not FrameworkElement target
            || FindPresenter(target) is not { ScrollOwner: { ViewportWidth: > 0 } scroll } presenter)
        {
            return;
        }
        var rect = e.TargetRect.IsEmpty ? new Rect(target.RenderSize) : e.TargetRect;
        // スクロールしていないときの、内容の左端から target までの距離
        double targetLeft = target.TransformToAncestor(presenter).Transform(new Point()).X + scroll.HorizontalOffset;
        double offset = OffsetFor(targetLeft + rect.X, rect.Width, scroll.ViewportWidth);
        e.Handled = true;
        _forwarding = true;
        try
        {
            target.BringIntoView(new Rect(offset - targetLeft, rect.Y, scroll.ViewportWidth, rect.Height));
        }
        finally
        {
            _forwarding = false;
        }
    }

    private static ScrollContentPresenter? FindPresenter(DependencyObject d)
    {
        for (var p = VisualTreeHelper.GetParent(d); p is not null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is ScrollContentPresenter s)
            {
                return s;
            }
        }
        return null;
    }
}
