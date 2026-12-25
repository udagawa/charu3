using System.Runtime.InteropServices;
using Charu4.Interop;

namespace Charu4.App.Tests;

/// <summary>
/// WPF の Clipboard.SetText を真似るクリップボードの所有者 (専用スレッド)。
/// CF_UNICODETEXT を遅延レンダリングで置き、busyMs 待った後、メッセージを処理せずに最大 openForMs の間クリップボードを開こうとする。
/// 開けたら全形式を書き出す (OleFlushClipboard 相当)。その後はメッセージを処理する。
/// </summary>
internal sealed class BusyDelayedRenderOwner : IDisposable
{
    private const uint WM_RENDERFORMAT = 0x0305;

    private readonly string _text;
    private readonly int _busyMs, _openForMs;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _placed = new();
    private readonly Native.WndProc _proc;
    private volatile bool _stop;

    /// <summary>全形式の書き出しまで終わった (成否は <see cref="Flushed"/>)。</summary>
    public ManualResetEventSlim Done { get; } = new();

    /// <summary>クリップボードを開いて全形式を書き出せた。</summary>
    public bool Flushed { get; private set; }

    /// <summary>クリップボードを開けなかったとき、開いていたプロセス。</summary>
    public System.Collections.Concurrent.ConcurrentBag<uint> HolderPids { get; } = new();

    [DllImport("user32.dll")]
    private static extern nint GetOpenClipboardWindow();

    public BusyDelayedRenderOwner(string text, int busyMs, int openForMs)
    {
        _text = text;
        _busyMs = busyMs;
        _openForMs = openForMs;
        _proc = WndProc;
        _thread = new Thread(Run) { IsBackground = true, Name = "BusyDelayedRenderOwner" };
        _thread.SetApartmentState(ApartmentState.STA);
    }

    /// <summary>遅延レンダリングで置き終わるまで待って戻る。</summary>
    public void Start()
    {
        _thread.Start();
        Assert.True(_placed.Wait(5000), "遅延レンダリングで置けません");
    }

    private void Run()
    {
        var hInst = Native.GetModuleHandle(null);
        var cls = "Charu4TestDelayedOwner" + Guid.NewGuid().ToString("N");
        var wc = new Native.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<Native.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
            hInstance = hInst,
            lpszClassName = cls,
        };
        Native.RegisterClassEx(ref wc);
        var hwnd = Native.CreateWindowEx(0, cls, "", 0x80000000 /* WS_POPUP */, 0, 0, 0, 0, 0, 0, hInst, 0);
        try
        {
            // 直前のテストの内容を他のプロセスが読んでいることがあるので、開けるまでやり直す
            if (hwnd != 0 && TestEdit.WaitUntil(() => Native.OpenClipboard(hwnd)))
            {
                Native.EmptyClipboard();
                // クリップボード履歴 (svchost) などが読みに来ると、テストの前に所有者とお互いを待ち合うので、読まないよう印を付ける
                Exclude();
                Native.SetClipboardData(Native.CF_UNICODETEXT, 0);
                Native.CloseClipboard();
                _placed.Set();
            }
            else
            {
                return;
            }

            // メッセージを処理しない待ち (WPF の Thread.Sleep)
            Thread.Sleep(_busyMs);
            var end = Environment.TickCount64 + _openForMs;
            while (Environment.TickCount64 < end)
            {
                if (Native.OpenClipboard(hwnd))
                {
                    Render();
                    Native.CloseClipboard();
                    Flushed = true;
                    break;
                }
                var holder = GetOpenClipboardWindow();
                Native.GetWindowThreadProcessId(holder, out uint pid);
                HolderPids.Add(pid);
                Thread.Sleep(20);
            }
            Done.Set();

            while (!_stop)
            {
                while (W.PeekMessage(out var msg, 0, 0, 0, W.PM_REMOVE))
                {
                    W.TranslateMessage(ref msg);
                    W.DispatchMessage(ref msg);
                }
                Thread.Sleep(5);
            }
        }
        finally
        {
            Done.Set();
            if (hwnd != 0)
            {
                Native.DestroyWindow(hwnd);
            }
        }
    }

    private static void Exclude()
    {
        var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, 1);
        Native.SetClipboardData(Native.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), h);
    }

    private void Render()
    {
        var bytes = System.Text.Encoding.Unicode.GetBytes(_text + "\0");
        var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)bytes.Length);
        var p = Native.GlobalLock(h);
        Marshal.Copy(bytes, 0, p, bytes.Length);
        Native.GlobalUnlock(h);
        Native.SetClipboardData(Native.CF_UNICODETEXT, h);
    }

    private nint WndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == WM_RENDERFORMAT && (uint)wParam == Native.CF_UNICODETEXT)
        {
            Render(); // 要求した側がクリップボードを開いている
            return 0;
        }
        return Native.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join(5000);
    }
}
