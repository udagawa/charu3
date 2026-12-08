using System.Collections.Concurrent;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using System.Runtime.InteropServices;
using FlaUI.Core.WindowsAPI;
using WinForms = System.Windows.Forms;

namespace Charu4.UiTests;

/// <summary>
/// 貼り付け先のウィンドウ (メモ帳の代わり)。テストのプロセスの専用 STA スレッドで WinForms のフォームを動かす。
/// 中身は複数行の TextBox (Win32 の EDIT) なので、キー送信・UI Automation での選択文字列の取得は普通のアプリと同じ。
/// </summary>
public sealed class TargetWindow : IDisposable
{
    public const string Caption = "Charu4 UiTest Target";

    private readonly Thread _thread;
    private readonly BlockingCollection<Action> _start = new();
    private WinForms.Form _form = null!;
    private WinForms.TextBox _box = null!;
    private readonly ConcurrentQueue<string> _events = new();

    /// <summary>テキストボックスが受け取ったキー・貼り付け (失敗したときの調査用)。</summary>
    public string Events => string.Join("\n", _events);

    /// <summary>受け取ったキー・WM_PASTE を記録するテキストボックス。</summary>
    private sealed class LoggingTextBox(ConcurrentQueue<string> events) : WinForms.TextBox
    {
        protected override void WndProc(ref WinForms.Message m)
        {
            string? name = m.Msg switch
            {
                0x0100 => $"KEYDOWN {(WinForms.Keys)(int)m.WParam}",
                0x0102 => $"CHAR {(int)m.WParam:X}",
                0x0302 => "WM_PASTE",
                0x0301 => "WM_COPY",
                0x0007 => "SETFOCUS",
                0x0008 => "KILLFOCUS",
                _ => null,
            };
            if (m.Msg == 0x0302)
            {
                // 貼り付けの時点のクリップボード: 開けるか・テキストがあるか
                bool text = IsClipboardFormatAvailable(13);
                bool open = OpenClipboard(Handle);
                if (open)
                {
                    CloseClipboard();
                }
                name += $" 開ける={open} テキスト={text} 開いている={Describe(GetOpenClipboardWindow())} seq={GetClipboardSequenceNumber()}";
            }
            if (name is not null)
            {
                events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} {name}");
            }
            base.WndProc(ref m);
            if (m.Msg == 0x0302)
            {
                events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} 貼り付け後 長さ={TextLength}");
            }
        }
    }

    public TargetWindow(string caption = Caption)
    {
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _form = new WinForms.Form
            {
                Text = caption,
                StartPosition = WinForms.FormStartPosition.Manual,
                Location = new System.Drawing.Point(40, 40),
                Size = new System.Drawing.Size(500, 300),
                // 他のウィンドウの後ろに出るとクリックが届かないので最前面にする (ポップアップはこれより後に最前面で出る)
                TopMost = true,
            };
            _box = new LoggingTextBox(_events) { Multiline = true, AcceptsTab = true, AcceptsReturn = true, Dock = WinForms.DockStyle.Fill, HideSelection = false };
            _form.Controls.Add(_box);
            _form.Shown += (_, _) => ready.Set();
            WinForms.Application.Run(_form);
        })
        { IsBackground = true, Name = "Target" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        Assert.True(ready.Wait(TimeSpan.FromSeconds(10)), "貼り付け先のウィンドウが表示されません");
    }

    public nint Handle => Invoke(() => _form.Handle);

    public string Text
    {
        get => Invoke(() => _box.Text);
        set => Invoke(() => _box.Text = value);
    }

    /// <summary>選択中の文字列 (UI スレッドから呼ぶ)。</summary>
    public string SelectedText => _box.SelectedText;

    /// <summary>選択範囲 (start から length 文字) を設定する。</summary>
    public void Select(int start, int length)
    {
        Invoke(() => _box.Select(start, length));
    }

    /// <summary>
    /// 前面に出し、テキストボックスにフォーカスを当ててカーソルを末尾に置く。
    /// クリックだと他の最前面のウィンドウ (ターミナルなど) に当たることがあるので、本体の FocusInfo.ForceForeground と同じ方法で出す。
    /// </summary>
    public void Activate()
    {
        var hwnd = Handle;
        Invoke(() => ForceForeground(hwnd));
        Assert.True(Retry.WhileFalse(() => GetForegroundWindow() == hwnd, TimeSpan.FromSeconds(3)).Result,
            $"貼り付け先のウィンドウを前面にできません (前面: {Describe(GetForegroundWindow())}, 自分: {Describe(hwnd)})");
        Invoke(() =>
        {
            _box.Focus();
            _box.Select(_box.TextLength, 0);
        });
    }

    /// <summary>テキストが条件を満たすまで待ち、最後のテキストを返す。</summary>
    public string WaitText(Func<string, bool> cond, int timeoutMs = 5000)
    {
        Retry.WhileFalse(() => cond(Text), TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(50));
        return Text;
    }

    public void SetClipboard(string text) => SetClipboard(text, null, null);

    /// <summary>テキストと、追加の形式 (名前で登録する形式とその中身) をクリップボードに置く。</summary>
    public void SetClipboard(string text, string? extraFormat, byte[]? extraData)
    {
        // WinForms の Clipboard (OLE) は設定とフラッシュで更新通知が 2 回出るので、Win32 API で 1 回だけ設定する。
        // 本体がクリップボードを開いていると失敗するので再試行する
        var hwnd = Handle;
        for (int i = 0; i < 50; i++)
        {
            if (OpenClipboard(hwnd))
            {
                try
                {
                    EmptyClipboard();
                    var bytes = System.Text.Encoding.Unicode.GetBytes(text + "\0");
                    var h = Marshal.AllocHGlobal(bytes.Length);
                    Marshal.Copy(bytes, 0, h, bytes.Length);
                    if (SetClipboardData(13 /* CF_UNICODETEXT */, h) == 0)
                    {
                        Marshal.FreeHGlobal(h);
                    }
                    if (extraFormat is not null && extraData is not null)
                    {
                        var x = Marshal.AllocHGlobal(Math.Max(extraData.Length, 1));
                        Marshal.Copy(extraData, 0, x, extraData.Length);
                        if (SetClipboardData(RegisterClipboardFormatW(extraFormat), x) == 0)
                        {
                            Marshal.FreeHGlobal(x);
                        }
                    }
                    return;
                }
                finally
                {
                    CloseClipboard();
                }
            }
            Thread.Sleep(100);
        }
        Assert.Fail($"クリップボードを設定できません。開いているウィンドウ: {Describe(GetOpenClipboardWindow())}");
    }

    /// <summary>画像 (w×h の単色) をクリップボードに置く。</summary>
    public void SetClipboardImage(int w, int h)
    {
        Invoke(() =>
        {
            using var bmp = new System.Drawing.Bitmap(w, h);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.CornflowerBlue);
            }
            WinForms.Clipboard.SetImage(bmp);
        });
    }

    public string GetClipboard()
    {
        return Invoke(() =>
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    return WinForms.Clipboard.GetText();
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    Thread.Sleep(50); // 他のプロセスが開いている
                }
            }
            return WinForms.Clipboard.GetText();
        });
    }

    public T Invoke<T>(Func<T> f) => (T)_form.Invoke(f)!;

    public void Invoke(Action a) => _form.Invoke(a);

    public void Dispose()
    {
        try
        {
            Invoke(() => _form.Close());
        }
        catch
        {
            // 既に閉じている
        }
        _thread.Join(3000);
    }

    private static void ForceForeground(nint hwnd)
    {
        var fg = GetForegroundWindow();
        uint fgTid = GetWindowThreadProcessId(fg, out _), myTid = GetCurrentThreadId();
        bool attached = fgTid != myTid && AttachThreadInput(myTid, fgTid, true);
        try
        {
            BringWindowToTop(hwnd);
            if (!SetForegroundWindow(hwnd))
            {
                // Alt を押して離すと SetForegroundWindow の制限が解除される (間に F24 を挟んでメニューを開かせない)
                Keyboard.Press(VirtualKeyShort.ALT);
                Keyboard.Type(VirtualKeyShort.F24);
                Keyboard.Release(VirtualKeyShort.ALT);
                SetForegroundWindow(hwnd);
            }
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(myTid, fgTid, false);
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint GetOpenClipboardWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormatW(string name);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool OpenClipboard(nint hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint SetClipboardData(uint format, nint h);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool BringWindowToTop(nint hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint from, uint to, bool attach);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    private static string Describe(nint hwnd)
    {
        var cls = new System.Text.StringBuilder(256);
        var title = new System.Text.StringBuilder(256);
        GetClassName(hwnd, cls, cls.Capacity);
        GetWindowText(hwnd, title, title.Capacity);
        GetWindowThreadProcessId(hwnd, out var pid);
        return $"0x{hwnd:X} {cls} '{title}' pid={pid}";
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetClassName(nint hwnd, System.Text.StringBuilder buf, int max);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetWindowText(nint hwnd, System.Text.StringBuilder buf, int max);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
}
