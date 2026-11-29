using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>Win32 クリップボード (Unicode テキスト) の読み書きと変更監視 (旧 CClipBord)。</summary>
internal sealed class ClipboardService : IDisposable
{
    private readonly nint _owner;
    private bool _listening;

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

    private static bool Open(nint owner)
    {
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

    /// <summary>テキストを設定 (空文字ならクリップボードを空にする)。</summary>
    public bool SetText(string text)
    {
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            Native.EmptyClipboard();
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
            return true;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    /// <summary>
    /// クリップボードの全形式を退避する。合計が <see cref="ClipboardSnapshot.MaxBytes"/> を超える場合や
    /// 開けなかった場合はテキストだけ退避する。
    /// </summary>
    public ClipboardSnapshot Snapshot()
    {
        var snap = new ClipboardSnapshot();
        if (Open(_owner))
        {
            bool ok;
            try
            {
                ok = snap.Capture();
            }
            finally
            {
                Native.CloseClipboard();
            }
            if (ok)
            {
                return snap;
            }
        }
        return ClipboardSnapshot.FromText(GetText());
    }

    /// <summary>退避した内容をクリップボードに戻す。</summary>
    public bool Restore(ClipboardSnapshot snap)
    {
        if (snap.TextOnly is { } text)
        {
            return SetText(text);
        }
        if (!Open(_owner))
        {
            return false;
        }
        try
        {
            snap.Restore();
            return true;
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    public void Dispose()
    {
        StopListening();
    }
}
