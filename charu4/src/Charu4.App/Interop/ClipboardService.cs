using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>Win32 クリップボード (Unicode テキスト) の読み書きと変更監視 (旧 CClipBord)。</summary>
internal sealed class ClipboardService : IDisposable
{
    private readonly nint _owner;
    private bool _listening;
    private int _writes; // クリップボードを書き換えた回数

    public ClipboardService(nint ownerWindow)
    {
        _owner = ownerWindow;
    }

    public void StartListening()
    {
        if (!_listening)
        {
            _listening = Native.AddClipboardFormatListener(_owner);
        }
    }

    public void StopListening()
    {
        if (_listening)
        {
            Native.RemoveClipboardFormatListener(_owner);
            _listening = false;
        }
    }

    /// <summary>監視を張り直す (旧 自己診断タイマー)。</summary>
    public void Reset()
    {
        StopListening();
        StartListening();
    }

    /// <summary>クリップボードの所有者がメッセージを処理できるようになるまで待つ上限。</summary>
    private const uint OwnerReadyTimeoutMs = 1000;

    /// <summary>
    /// クリップボードを開く前に、今の所有者 (他のスレッドのウィンドウ) がメッセージを処理できる状態になるまで待つ。
    /// 開いたまま GetClipboardData (遅延レンダリングの形式) や EmptyClipboard をすると、所有者に WM_RENDERFORMAT /
    /// WM_DESTROYCLIPBOARD を SendMessage して応答を待つ。所有者がメッセージを処理せずにクリップボードを開こうとし続けていると
    /// (WPF の Clipboard.SetText: OleSetClipboard の後の OleFlushClipboard。SourceTree からのコピーで固まった)、
    /// お互いを待ち合って両方とも固まる。待っても応答しない (応答なしのアプリを含む) ときは開かない。
    /// </summary>
    private static bool WaitOwnerReady()
    {
        var owner = Native.GetClipboardOwner();
        if (owner == 0 || !Native.IsWindow(owner) || Native.GetWindowThreadProcessId(owner, out _) == Native.GetCurrentThreadId())
        {
            return true;
        }
        if (Native.SendMessageTimeout(owner, Native.WM_NULL, 0, 0, Native.SMTO_ABORTIFHUNG, OwnerReadyTimeoutMs, out _) != 0)
        {
            return true;
        }
        Native.GetWindowThreadProcessId(owner, out uint pid);
        Log.Info($"Clipboard: 所有者 (pid={pid} {Native.GetClassName(owner)}) が応答しないので開かない");
        return false;
    }

    private static bool Open(nint owner)
    {
        if (!WaitOwnerReady())
        {
            return false;
        }
        for (int i = 0; i < 10; i++)
        {
            if (Native.OpenClipboard(owner))
            {
                return true;
            }
            Thread.Sleep(20);
        }
        return false;
    }

    /// <summary>
    /// クリップボードを書き換えた後、他のプロセスが中身を読み終えるまで待つ (最初に settleMs、その後は開けるようになるまで最大 maxMs)。
    /// 書き換えると、監視しているアプリ (リモート デスクトップ / WSLg の msrdc.exe・クリップボード管理ソフトなど) がすぐに読みに来る。
    /// その間に貼り付け・コピーのキーを送ると、貼り付け先がクリップボードを開けずに何もしないことがある。
    /// 待つ間も SendMessage で送られたメッセージは処理する (相手が所有者の Charu4 に問い合わせることがあるため)。
    /// </summary>
    public void WaitOthersDone(int settleMs = 30, int maxMs = 300)
    {
        Native.SleepPumpingSent(settleMs);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxMs)
        {
            if (Native.OpenClipboard(_owner))
            {
                Native.CloseClipboard();
                if (sw.ElapsedMilliseconds > 0)
                {
                    Log.Info($"Clipboard: 他のプロセスが開いていたので {sw.ElapsedMilliseconds}ms 待った");
                }
                return;
            }
            Native.SleepPumpingSent(5);
        }
        Log.Info($"Clipboard: {maxMs}ms 待っても他のプロセスが開いたまま");
    }

    // パスワードマネージャー等が「履歴・監視アプリに渡さない」ことを示す形式
    // https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats#cloud-clipboard-and-clipboard-history-formats
    private static readonly uint FmtExcludeMonitor = Native.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");
    private static readonly uint FmtCanIncludeHistory = Native.RegisterClipboardFormatW("CanIncludeInClipboardHistory");
    private static readonly uint FmtViewerIgnore = Native.RegisterClipboardFormatW("Clipboard Viewer Ignore");

    /// <summary>
    /// 現在のクリップボードが履歴に残すべきでない内容か
    /// (ExcludeClipboardContentFromMonitorProcessing / Clipboard Viewer Ignore がある、または CanIncludeInClipboardHistory が 0)。
    /// クリップボードを開いた状態で呼ぶこと。
    /// </summary>
    private static bool IsSensitive()
    {
        if (Native.IsClipboardFormatAvailable(FmtExcludeMonitor) || Native.IsClipboardFormatAvailable(FmtViewerIgnore))
        {
            return true;
        }
        if (Native.IsClipboardFormatAvailable(FmtCanIncludeHistory))
        {
            var h = Native.GetClipboardData(FmtCanIncludeHistory);
            var p = h == 0 ? 0 : Native.GlobalLock(h);
            if (p != 0)
            {
                try
                {
                    return Marshal.ReadInt32(p) == 0;
                }
                finally
                {
                    Native.GlobalUnlock(h);
                }
            }
        }
        return false;
    }

    /// <summary>「履歴・監視アプリに渡さない」印を付ける。クリップボードを開いて、内容を置いた後に呼ぶこと。</summary>
    private static void MarkSensitive()
    {
        if (!IsSensitive() && !SetGlobal(FmtExcludeMonitor, [0]))
        {
            Log.Info("Clipboard: 履歴に残さない印を付けられない");
        }
    }

    /// <summary>テキストを取得。取得できなければ false (テキスト以外の形式なら空文字で true)。</summary>
    public bool TryGetText(out string text)
    {
        return TryGetText(out text, out _);
    }

    /// <summary>テキストと「履歴に残すべきでない内容か」を取得。</summary>
    public bool TryGetText(out string text, out bool sensitive)
    {
        text = "";
        sensitive = false;
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            sensitive = IsSensitive();
            if (!Native.IsClipboardFormatAvailable(Native.CF_UNICODETEXT))
            {
                return true;
            }
            var h = Native.GetClipboardData(Native.CF_UNICODETEXT);
            if (h == 0)
            {
                return false;
            }
            var p = Native.GlobalLock(h);
            if (p == 0)
            {
                return false;
            }
            try
            {
                text = Marshal.PtrToStringUni(p) ?? "";
            }
            finally
            {
                Native.GlobalUnlock(h);
            }
            return true;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    public string GetText()
    {
        TryGetText(out var s);
        return s;
    }

    /// <summary>テキストを設定 (空文字ならクリップボードを空にする)。sensitive なら、履歴に残さない印も付ける。</summary>
    public bool SetText(string text, bool sensitive = false)
    {
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            Native.EmptyClipboard();
            _writes++;
            if (text.Length == 0)
            {
                return true;
            }
            var bytes = (text.Length + 1) * 2;
            var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)bytes);
            if (h == 0)
            {
                return false;
            }
            var p = Native.GlobalLock(h);
            Marshal.Copy(text.ToCharArray(), 0, p, text.Length);
            Marshal.WriteInt16(p, text.Length * 2, 0);
            Native.GlobalUnlock(h);
            if (Native.SetClipboardData(Native.CF_UNICODETEXT, h) == 0)
            {
                Native.GlobalFree(h);
                return false;
            }
            if (sensitive)
            {
                MarkSensitive();
            }
            return true;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    /// <summary>
    /// クリップボードの全形式を退避する。合計が <see cref="ClipboardSnapshot.MaxBytes"/> を超える場合や
    /// 読めない形式しかない場合はテキストだけ退避する。それもできなければ <see cref="ClipboardSnapshot.Failed"/>。
    /// </summary>
    public ClipboardSnapshot Snapshot(long maxBytes = ClipboardSnapshot.MaxBytes)
    {
        uint seq = Native.GetClipboardSequenceNumber();
        if (!Open(_owner))
        {
            Log.Info("Clipboard: 開けないので退避できない");
            return ClipboardSnapshot.Failure(seq, _writes);
        }
        try
        {
            // 開いている間は他のプロセスが書き換えられないので、番号と内容が一致する
            var snap = new ClipboardSnapshot { Sequence = Native.GetClipboardSequenceNumber(), Sensitive = IsSensitive() };
            if (snap.Capture(maxBytes))
            {
                return snap;
            }
        }
        finally
        {
            Native.CloseClipboard();
        }
        seq = Native.GetClipboardSequenceNumber();
        return TryGetText(out var text, out bool sensitive) ? ClipboardSnapshot.FromText(text, seq, sensitive) : ClipboardSnapshot.Failure(seq, _writes);
    }

    /// <summary>
    /// 退避した内容をクリップボードに戻す。退避した後に書き換わっていなければ何もしない
    /// (テキストだけ退避したときに、残っている画像などを消さないため)。戻せなければ false。
    /// </summary>
    public bool Restore(ClipboardSnapshot snap)
    {
        if (Native.GetClipboardSequenceNumber() == snap.Sequence)
        {
            return true;
        }
        if (snap.Failed)
        {
            // Charu4 が書き込んでいなければ、所有者の書き出しなどで番号が変わっただけなので、元の内容のまま
            return snap.Writes == _writes;
        }
        if (snap.TextOnly is { } text)
        {
            return SetText(text, snap.Sensitive);
        }
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            bool ok = snap.Restore();
            if (ok && snap.Sensitive)
            {
                MarkSensitive();
            }
            return ok;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    // ---- 画像 (I7) ----

    private const uint CF_DIB = 8, CF_DIBV5 = 17;
    private static readonly uint FmtPng = Native.RegisterClipboardFormatW("PNG");

    /// <summary>
    /// 画像を取得。"PNG" 形式 (ブラウザ・Office 等) があればそのまま、無ければ CF_DIBV5 / CF_DIB を返す。
    /// maxBytes を超える画像や、画像が無いときは false。
    /// </summary>
    public bool TryGetImage(long maxBytes, out byte[]? png, out byte[]? dib)
    {
        png = null;
        dib = null;
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            if (Native.IsClipboardFormatAvailable(FmtPng))
            {
                png = ReadFormat(FmtPng, maxBytes);
            }
            if (png is null)
            {
                foreach (var f in new[] { CF_DIBV5, CF_DIB })
                {
                    if (Native.IsClipboardFormatAvailable(f) && ReadFormat(f, maxBytes) is { } d)
                    {
                        dib = d;
                        break;
                    }
                }
            }
            return png is not null || dib is not null;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    private static byte[]? ReadFormat(uint format, long maxBytes)
    {
        var h = Native.GetClipboardData(format);
        if (h == 0)
        {
            return null;
        }
        long size = (long)Native.GlobalSize(h);
        if (size <= 0 || size > maxBytes)
        {
            return null;
        }
        var p = Native.GlobalLock(h);
        if (p == 0)
        {
            return null;
        }
        try
        {
            var buf = new byte[size];
            Marshal.Copy(p, buf, 0, (int)size);
            return buf;
        }
        finally
        {
            Native.GlobalUnlock(h);
        }
    }

    /// <summary>画像をクリップボードに置く (CF_DIB と "PNG" の両方)。</summary>
    public bool SetImage(byte[] dib, byte[] png)
    {
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            Native.EmptyClipboard();
            _writes++;
            bool ok = SetGlobal(CF_DIB, dib);
            SetGlobal(FmtPng, png);
            return ok;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    private static bool SetGlobal(uint format, byte[] data)
    {
        var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)data.Length);
        if (h == 0)
        {
            return false;
        }
        var p = Native.GlobalLock(h);
        if (p == 0)
        {
            Native.GlobalFree(h);
            return false;
        }
        Marshal.Copy(data, 0, p, data.Length);
        Native.GlobalUnlock(h);
        if (Native.SetClipboardData(format, h) == 0)
        {
            Native.GlobalFree(h);
            return false;
        }
        return true;
    }

    public void Dispose()
    {
        StopListening();
    }
}
