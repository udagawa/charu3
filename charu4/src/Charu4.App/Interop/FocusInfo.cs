using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>貼り付け先のウィンドウ/フォーカス情報 (旧 FOCUS_INFO / CGeneral::getCaretPos 等)。</summary>
internal sealed class FocusInfo
{
    public nint ActiveWindow { get; private set; }
    public nint FocusWindow { get; private set; }

    public string ActiveTitle => Native.GetWindowTitle(ActiveWindow);

    /// <summary>現在の前面ウィンドウとフォーカス・キャレット位置を取得。キャレットが無ければ null。</summary>
    public Native.POINT? Capture()
    {
        var fg = Native.GetForegroundWindow();
        var tid = Native.GetWindowThreadProcessId(fg, out _);
        var gti = new Native.GUITHREADINFO { cbSize = Marshal.SizeOf<Native.GUITHREADINFO>() };
        ActiveWindow = fg;
        FocusWindow = fg;
        if (!Native.GetGUIThreadInfo(tid, ref gti))
        {
            return null;
        }
        if (gti.hwndActive != 0)
        {
            ActiveWindow = gti.hwndActive;
        }
        if (gti.hwndFocus != 0)
        {
            FocusWindow = gti.hwndFocus;
        }
        if (gti.hwndCaret == 0)
        {
            return null;
        }
        var pt = new Native.POINT { X = gti.rcCaret.Left, Y = gti.rcCaret.Bottom };
        Native.ClientToScreen(gti.hwndCaret, ref pt);
        return pt;
    }

    /// <summary>保存したウィンドウを前面に戻してフォーカスを復帰 (旧 setFocusInfo)。</summary>
    public void Restore()
    {
        if (ActiveWindow == 0 || !Native.IsWindow(ActiveWindow))
        {
            return;
        }
        ForceForeground(ActiveWindow);
        if (FocusWindow != 0 && Native.IsWindow(FocusWindow))
        {
            var targetTid = Native.GetWindowThreadProcessId(FocusWindow, out _);
            var myTid = Native.GetCurrentThreadId();
            Native.AttachThreadInput(myTid, targetTid, true);
            Native.SetFocus(FocusWindow);
            Native.AttachThreadInput(myTid, targetTid, false);
        }
    }

    /// <summary>フォアグラウンド制限を回避して前面化 (旧 setAbsoluteForegroundWindow)。</summary>
    public static void ForceForeground(nint hWnd)
    {
        var fg = Native.GetForegroundWindow();
        if (fg == hWnd)
        {
            return;
        }
        var fgTid = Native.GetWindowThreadProcessId(fg, out _);
        var myTid = Native.GetCurrentThreadId();
        bool attached = fgTid != myTid && Native.AttachThreadInput(myTid, fgTid, true);
        try
        {
            Native.BringWindowToTop(hWnd);
            if (!Native.SetForegroundWindow(hWnd))
            {
                // Alt を押して離すと SetForegroundWindow の制限が解除される。
                // Alt だけだと前面のアプリがメニューを開き、ポップアップがすぐ閉じる (HK-01/02) ので、間に別のキーを挟む
                InputSender.TapAltMasked();
                bool ok = Native.SetForegroundWindow(hWnd);
                Log.Info($"ForceForeground: Alt で再試行 {(ok ? "成功" : "失敗")}");
            }
        }
        finally
        {
            if (attached)
            {
                Native.AttachThreadInput(myTid, fgTid, false);
            }
        }
    }
}
