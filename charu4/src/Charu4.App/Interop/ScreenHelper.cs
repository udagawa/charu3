using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>モニター作業領域の取得・位置補正 (旧 reviseWindowPos)。</summary>
internal static class ScreenHelper
{
    public static Native.RECT WorkAreaAt(int x, int y)
    {
        var mon = Native.MonitorFromPoint(new Native.POINT { X = x, Y = y }, Native.MONITOR_DEFAULTTONEAREST);
        var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
        Native.GetMonitorInfo(mon, ref mi);
        return mi.rcWork;
    }

    /// <summary>ウィンドウ (物理ピクセル) が作業領域からはみ出さないよう補正。</summary>
    public static (int X, int Y) Revise(int x, int y, int width, int height)
    {
        var r = WorkAreaAt(x, y);
        if (y + height > r.Bottom)
        {
            y = r.Bottom - height;
        }
        if (x + width > r.Right)
        {
            x = r.Right - width;
        }
        if (y < r.Top)
        {
            y = r.Top;
        }
        if (x < r.Left)
        {
            x = r.Left;
        }
        return (x, y);
    }
}

/// <summary>IME のオン/オフ (旧 ImmSetOpenStatus)。</summary>
internal static class Ime
{
    public static bool GetOpen(nint hwnd)
    {
        var ime = Native.ImmGetDefaultIMEWnd(hwnd);
        return ime != 0 && Native.SendMessage(ime, Native.WM_IME_CONTROL, Native.IMC_GETOPENSTATUS, 0) != 0;
    }

    public static void SetOpen(nint hwnd, bool open)
    {
        var ime = Native.ImmGetDefaultIMEWnd(hwnd);
        if (ime != 0)
        {
            Native.SendMessage(ime, Native.WM_IME_CONTROL, Native.IMC_SETOPENSTATUS, open ? 1 : 0);
        }
    }
}

internal static class Sound
{
    public static void Play(string path)
    {
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            Native.PlaySound(path, 0, Native.SND_ASYNC | Native.SND_FILENAME | Native.SND_NODEFAULT);
        }
    }
}
