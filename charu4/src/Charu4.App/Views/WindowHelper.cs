using Charu4.Interop;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Charu4.Views;

/// <summary>ダイアログ用ウィンドウの共通設定。</summary>
internal static class WindowHelper
{
    /// <summary>サイズ (96dpi 基準) を決めてマウスカーソルのあるモニター中央に配置し、最前面で表示する。</summary>
    public static void ShowDialog(Window w, string title, int width, int height)
    {
        w.Title = title;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        w.AppWindow.SetPresenter(presenter);
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "Charu4.ico");
        if (File.Exists(icon))
        {
            w.AppWindow.SetIcon(icon);
        }
        Native.GetCursorPos(out var cur);
        double scale = PopupWindow.ScaleAt(cur.X, cur.Y);
        int pw = (int)(width * scale), ph = (int)(height * scale);
        var wa = ScreenHelper.WorkAreaAt(cur.X, cur.Y);
        int x = wa.Left + Math.Max(0, (wa.Right - wa.Left - pw) / 2);
        int y = wa.Top + Math.Max(0, (wa.Bottom - wa.Top - ph) / 2);
        w.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, pw, ph));
        w.Activate();
        FocusInfo.ForceForeground(WinRT.Interop.WindowNative.GetWindowHandle(w));
    }

    public static nint Hwnd(Window w)
    {
        return WinRT.Interop.WindowNative.GetWindowHandle(w);
    }
}
