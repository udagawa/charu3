using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Charu4.Interop;

namespace Charu4.App.Tests;

/// <summary>クリップボードやフォーカスは OS 全体で 1 つなので、このコレクションのテストは並列に動かさない。</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DesktopCollection : ICollectionFixture<ClipboardGuard>
{
    public const string Name = "Desktop";
}

/// <summary>
/// クリップボードの所有者ウィンドウ (アプリと同じく非表示のウィンドウ。所有者なしでは SetClipboardData が失敗する)。
/// テストの前後で利用者のクリップボードを退避・復元する。
/// </summary>
public sealed class ClipboardGuard : IDisposable
{
    private readonly UiThread _ui = new();
    private readonly MessageWindow _owner;
    private readonly ClipboardSnapshot? _saved;

    public ClipboardGuard()
    {
        _owner = _ui.Invoke(() => new MessageWindow());
        // 退避できないとき (デスクトップが使えない) は、終了時に空で上書きしないよう復元もしない
        _saved = Env.DesktopAvailable.Value ? Clipboard().Snapshot() : null;
    }

    internal nint Owner => _owner.Handle;

    internal ClipboardService Clipboard() => new(Owner);

    public void Dispose()
    {
        if (_saved is not null)
        {
            Clipboard().Restore(_saved);
        }
        _ui.Invoke(() => _owner.Dispose());
        _ui.Dispose();
    }
}

/// <summary>テストを実行できる環境か。</summary>
internal static class Env
{
    /// <summary>CI など、デスクトップを使うテストを必ず実行する環境 (使えなければスキップではなく失敗にする)。</summary>
    public static bool UiTests => Environment.GetEnvironmentVariable("CHARU4_UI_TESTS") == "1";

    /// <summary>
    /// クリップボードを使えるか。PC がロックされているときなど、操作中のデスクトップでないと
    /// OpenClipboard が ERROR_ACCESS_DENIED になる。
    /// </summary>
    public static readonly Lazy<bool> DesktopAvailable = new(() =>
    {
        if (!Native.OpenClipboard(0))
        {
            return false;
        }
        Native.CloseClipboard();
        return true;
    });
}

/// <summary>クリップボード・ウィンドウを使うテスト (キーは送らない)。デスクトップが使えなければスキップ (CI では失敗)。</summary>
public sealed class DesktopFactAttribute : FactAttribute
{
    public DesktopFactAttribute()
    {
        if (!Env.UiTests && !Env.DesktopAvailable.Value)
        {
            Skip = "デスクトップ (クリップボード) が使えません。PC のロック中など";
        }
    }
}

/// <summary><see cref="DesktopFactAttribute"/> の Theory 版。</summary>
public sealed class DesktopTheoryAttribute : TheoryAttribute
{
    public DesktopTheoryAttribute()
    {
        if (!Env.UiTests && !Env.DesktopAvailable.Value)
        {
            Skip = "デスクトップ (クリップボード) が使えません。PC のロック中など";
        }
    }
}

/// <summary>キー送信・フォーカスを使うテスト。CHARU4_UI_TESTS=1 のときだけ実行 (手元のデスクトップを勝手に操作しないため)。</summary>
public sealed class UiFactAttribute : FactAttribute
{
    public UiFactAttribute()
    {
        if (!Env.UiTests)
        {
            Skip = "キー送信を使うテスト。CHARU4_UI_TESTS=1 で実行";
        }
    }
}

/// <summary>メッセージループを回す専用スレッド (ウィンドウはこのスレッドで作り、操作もここで行う)。</summary>
internal sealed class UiThread : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;
    private volatile bool _stop;

    public UiThread()
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = "TestUi" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    private void Loop()
    {
        while (!_stop)
        {
            while (W.PeekMessage(out var msg, 0, 0, 0, W.PM_REMOVE))
            {
                W.TranslateMessage(ref msg);
                W.DispatchMessage(ref msg);
            }
            if (_queue.TryTake(out var action, 5))
            {
                action();
            }
        }
    }

    public T Invoke<T>(Func<T> f)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(() =>
        {
            try
            {
                tcs.SetResult(f());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        if (!tcs.Task.Wait(TimeSpan.FromSeconds(10)))
        {
            throw new TimeoutException("UI スレッドが応答しません");
        }
        return tcs.Task.Result;
    }

    public void Invoke(Action a)
    {
        Invoke(() =>
        {
            a();
            return 0;
        });
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join(2000);
    }
}

/// <summary>
/// テスト用の Win32 EDIT コントロール。実際のアプリと同じく、トップレベルウィンドウの子として作る
/// (トップレベルの EDIT は UI Automation ではウィンドウとして扱われ、TextPattern を持たない)。
/// </summary>
internal sealed class TestEdit : IDisposable
{
    public UiThread Ui { get; } = new();
    public nint Frame { get; }
    public nint Hwnd { get; }

    /// <param name="richEdit">RichEdit (RICHEDIT50W) にする。UI Automation の TextPattern を自分で実装しているコントロール。</param>
    public TestEdit(bool visible, bool richEdit = false)
    {
        uint frameStyle = W.WS_OVERLAPPED | W.WS_CAPTION | (visible ? W.WS_VISIBLE : 0);
        Frame = Ui.Invoke(() => W.CreateWindowExW(0, "STATIC", "Charu4 Test", frameStyle, 100, 100, 420, 240, 0, 0, 0, 0));
        Assert.NotEqual(0, Frame);
        uint style = W.WS_CHILD | W.WS_VISIBLE | W.ES_MULTILINE | W.ES_AUTOVSCROLL;
        if (richEdit)
        {
            Assert.NotEqual(0, W.LoadLibraryW("Msftedit.dll"));
        }
        Hwnd = Ui.Invoke(() => W.CreateWindowExW(0, richEdit ? "RICHEDIT50W" : "EDIT", "", style, 0, 0, 400, 200, Frame, 0, 0, 0));
        Assert.NotEqual(0, Hwnd);
    }

    public string Text
    {
        get => Ui.Invoke(() =>
        {
            int len = (int)W.SendMessageW(Hwnd, W.WM_GETTEXTLENGTH, 0, 0);
            var buf = new char[len + 1];
            W.SendMessageW(Hwnd, W.WM_GETTEXT, (nuint)buf.Length, buf);
            return new string(buf, 0, len);
        });
        set => Ui.Invoke(() => W.SendMessageW(Hwnd, W.WM_SETTEXT, 0, value));
    }

    public void Select(int start, int end)
    {
        Ui.Invoke(() => W.SendMessageW(Hwnd, W.EM_SETSEL, (nuint)start, end));
    }

    /// <summary>前面に出してキーボードフォーカスを当てる。できなければ (キーを誤送信しないよう) テストを失敗させる。</summary>
    public void Activate()
    {
        Ui.Invoke(() =>
        {
            FocusInfo.ForceForeground(Frame);
            W.SetFocus(Hwnd);
        });
        Assert.True(WaitUntil(() => Native.GetForegroundWindow() == Frame), "テスト用ウィンドウを前面にできませんでした");
        Ui.Invoke(() => W.SetFocus(Hwnd));
    }

    /// <summary>条件が満たされるまで待つ (メッセージ処理は UI スレッドが行う)。</summary>
    public static bool WaitUntil(Func<bool> cond, int timeoutMs = 3000)
    {
        var end = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < end)
        {
            if (cond())
            {
                return true;
            }
            Thread.Sleep(20);
        }
        return cond();
    }

    public void Dispose()
    {
        Ui.Invoke(() => W.DestroyWindow(Frame));
        Ui.Dispose();
    }
}

/// <summary>テストだけで使う Win32 API。</summary>
internal static class W
{
    public const uint WS_OVERLAPPED = 0, WS_CAPTION = 0x00C00000, WS_VISIBLE = 0x10000000, WS_CHILD = 0x40000000, ES_MULTILINE = 0x4, ES_AUTOVSCROLL = 0x40;
    public const uint WM_SETTEXT = 0x000C, WM_GETTEXT = 0x000D, WM_GETTEXTLENGTH = 0x000E, WM_PASTE = 0x0302, EM_SETSEL = 0x00B1;
    public const uint PM_REMOVE = 1;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowExW(uint exStyle, string className, string title, uint style,
        int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(nint hwnd);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern nint LoadLibraryW(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint SendMessageW(nint hwnd, uint msg, nuint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint SendMessageW(nint hwnd, uint msg, nuint wParam, string lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint SendMessageW(nint hwnd, uint msg, nuint wParam, [Out] char[] lParam);

    [DllImport("user32.dll")]
    public static extern nint SetFocus(nint hwnd);

    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out Native.MSG msg, nint hwnd, uint min, uint max, uint remove);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref Native.MSG msg);

    [DllImport("user32.dll")]
    public static extern nint DispatchMessage(ref Native.MSG msg);
}
