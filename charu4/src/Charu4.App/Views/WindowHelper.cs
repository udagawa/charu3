using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Charu4.Interop;

namespace Charu4.Views;

/// <summary>ダイアログ用ウィンドウの共通設定。</summary>
internal static class WindowHelper
{
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint after, int x, int y, int cx, int cy, uint flags);

    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;

    /// <summary>サイズ (96dpi 基準) を決めてマウスカーソルのあるモニター中央に配置し、最前面で表示する。</summary>
    public static void ShowDialog(Window w, string title, int width, int height)
    {
        w.Title = title;
        w.Topmost = true;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "Charu4.ico");
        if (File.Exists(icon))
        {
            try
            {
                w.Icon = BitmapFrame.Create(new Uri(icon));
            }
            catch (Exception)
            {
                // アイコンが読めなくても表示はする
            }
        }
        var hwnd = new WindowInteropHelper(w).EnsureHandle();
        Native.GetCursorPos(out var cur);
        double scale = PopupWindow.ScaleAt(cur.X, cur.Y);
        int pw = (int)(width * scale), ph = (int)(height * scale);
        var wa = ScreenHelper.WorkAreaAt(cur.X, cur.Y);
        int x = wa.Left + Math.Max(0, (wa.Right - wa.Left - pw) / 2);
        int y = wa.Top + Math.Max(0, (wa.Bottom - wa.Top - ph) / 2);
        // DPI の違うモニターへ移るときに WPF がサイズを換算し直すので、移動してからサイズを決める
        SetWindowPos(hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        SetWindowPos(hwnd, 0, 0, 0, pw, ph, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
        w.Show();
        w.Activate();
        FocusInfo.ForceForeground(hwnd);
    }

    public static nint Hwnd(Window w)
    {
        return new WindowInteropHelper(w).Handle;
    }
}
