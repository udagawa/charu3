using Charu4.Core.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Charu4.Views;

/// <summary>ポップアップ (TODO10 で本実装)。</summary>
internal sealed class PopupWindow : Window
{
    private readonly AppController _app;
    public nint Hwnd { get; }

    public PopupWindow(AppController app)
    {
        _app = app;
        Hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        Content = new TextBlock { Text = "TODO10" };
    }

    public static double ScaleAt(int x, int y)
    {
        return 1.0;
    }

    public void ShowPopup(int x, int y, int w, int h, bool keepSelection, DataItem? openItem)
    {
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, w, h));
        AppWindow.Show();
    }

    public void CancelPopup()
    {
        AppWindow.Hide();
        _app.OnPopupClosed(new PopupResult(false, null, Array.Empty<DataItem>()));
    }

    public void ReloadTree()
    {
    }

    public void RefreshIfVisible()
    {
    }

    public void ApplyVisual()
    {
    }

    public void DestroyPopup()
    {
    }
}
