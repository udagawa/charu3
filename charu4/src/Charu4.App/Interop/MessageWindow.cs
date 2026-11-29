using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>
/// ホットキー・クリップボード更新・タイマー・トレイ通知を受け取る非表示の Win32 ウィンドウ。
/// UI スレッドで生成すること (WinUI のメッセージループで処理される)。
/// </summary>
internal sealed class MessageWindow : IDisposable
{
    public const uint WM_TRAY = Native.WM_APP + 100;

    // ウィンドウクラスの WndProc は最初に登録したインスタンスのものになるので、インスタンスごとにクラス名を分ける
    private static int _count;
    private readonly string _className = "Charu4MessageWindow" + Interlocked.Increment(ref _count);
    private readonly Native.WndProc _proc; // GC されないよう保持
    private readonly uint _taskbarCreated;

    public nint Handle { get; }

    public event Action<int>? HotKey;
    public event Action? ClipboardUpdate;
    public event Action<nuint>? Timer;
    /// <summary>トレイアイコンのマウスイベント (WM_LBUTTONUP 等)。</summary>
    public event Action<uint>? TrayEvent;
    public event Action? TaskbarCreated;
    /// <summary>任意のアプリ定義メッセージ (PostMessage で UI スレッドへ処理を戻す用途)。</summary>
    public event Action<uint, nuint, nint>? AppMessage;

    public MessageWindow()
    {
        _proc = WndProc;
        var hInst = Native.GetModuleHandle(null);
        var wc = new Native.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<Native.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
            hInstance = hInst,
            lpszClassName = _className,
        };
        Native.RegisterClassEx(ref wc);
        // トレイの TaskbarCreated を受け取るため message-only ではなく非表示のトップレベルウィンドウにする
        Handle = Native.CreateWindowEx(Native.WS_EX_TOOLWINDOW, _className, "Charu4", 0x80000000 /* WS_POPUP */,
            0, 0, 0, 0, 0, 0, hInst, 0);
        if (Handle == 0)
        {
            throw new InvalidOperationException($"メッセージウィンドウの作成に失敗しました ({Marshal.GetLastWin32Error()})");
        }
        _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    }

    private nint WndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        try
        {
            switch (msg)
            {
                case Native.WM_HOTKEY:
                    HotKey?.Invoke((int)wParam);
                    return 0;
                case Native.WM_CLIPBOARDUPDATE:
                    ClipboardUpdate?.Invoke();
                    return 0;
                case Native.WM_TIMER:
                    Timer?.Invoke(wParam);
                    return 0;
                case WM_TRAY:
                    TrayEvent?.Invoke((uint)(lParam & 0xffff));
                    return 0;
            }
            if (msg == _taskbarCreated && _taskbarCreated != 0)
            {
                TaskbarCreated?.Invoke();
                return 0;
            }
            if (msg >= Native.WM_APP && msg < 0xC000)
            {
                AppMessage?.Invoke(msg, wParam, lParam);
                return 0;
            }
        }
        catch (Exception ex)
        {
            Log.Error("WndProc", ex);
        }
        return Native.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public void SetTimer(nuint id, int ms)
    {
        Native.SetTimer(Handle, id, (uint)Math.Max(ms, 10), 0);
    }

    public void KillTimer(nuint id)
    {
        Native.KillTimer(Handle, id);
    }

    public void Post(uint msg, nuint wParam = 0, nint lParam = 0)
    {
        Native.PostMessage(Handle, msg, wParam, lParam);
    }

    public void Dispose()
    {
        Native.DestroyWindow(Handle);
    }
}
