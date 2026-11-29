using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>
/// 同期モーダルの文字列入力ダイアログ (入力プラグイン用)。
/// メモリ上のダイアログテンプレートから Win32 の DialogBoxIndirectParam で表示する (WinForms 等に依存しない)。
/// </summary>
internal static class InputBox
{
    private const int IdEdit = 100, IDOK = 1, IDCANCEL = 2;
    private const uint WM_INITDIALOG = 0x0110, WM_COMMAND = 0x0111, WM_GETTEXTLENGTH = 0x000E, EM_SETSEL = 0x00B1;
    private const uint WS_POPUP = 0x80000000, WS_CAPTION = 0x00C00000, WS_SYSMENU = 0x00080000, WS_VISIBLE = 0x10000000,
        WS_CHILD = 0x40000000, WS_TABSTOP = 0x00010000, WS_BORDER = 0x00800000, DS_SETFONT = 0x40, DS_MODALFRAME = 0x80,
        ES_AUTOHSCROLL = 0x80, BS_DEFPUSHBUTTON = 0x1, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80;
    private const uint SWP_NOSIZE = 0x1, SWP_NOZORDER = 0x4;

    private delegate nint DlgProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint DialogBoxIndirectParamW(nint hInstance, nint template, nint owner, DlgProc proc, nint initParam);

    [DllImport("user32.dll")]
    private static extern bool EndDialog(nint hwnd, nint result);

    [DllImport("user32.dll")]
    private static extern nint GetDlgItem(nint hwnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetDlgItemTextW(nint hwnd, int id, string text);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(nint hwnd, char[] buf, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageW(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint hwnd, uint msg, nint wParam, nint lParam);

    /// <summary>表示中のダイアログ (なければ 0)。</summary>
    private static nint _open;

    /// <summary>
    /// 表示中なら「キャンセル」で閉じて true を返す。
    /// マクロ実行中は Esc がマクロ中止のホットキーになるので、その代わりに呼ぶ。
    /// </summary>
    public static bool CancelOpen()
    {
        var h = Interlocked.CompareExchange(ref _open, 0, 0);
        if (h == 0)
        {
            return false;
        }
        PostMessageW(h, WM_COMMAND, IDCANCEL, 0);
        return true;
    }

    public static string? Show(string title, string defaultText)
    {
        string? result = null;
        DlgProc proc = (hwnd, msg, wParam, lParam) =>
        {
            switch (msg)
            {
                case WM_INITDIALOG:
                    Interlocked.Exchange(ref _open, hwnd);
                    SetDlgItemTextW(hwnd, IdEdit, defaultText);
                    PlaceNearCursor(hwnd);
                    FocusInfo.ForceForeground(hwnd);
                    var edit = GetDlgItem(hwnd, IdEdit);
                    SetFocus(edit);
                    SendMessageW(edit, EM_SETSEL, 0, -1);
                    return 0; // フォーカスは自分で設定した
                case WM_COMMAND:
                    int id = (int)(wParam & 0xFFFF);
                    if (id == IDOK)
                    {
                        var e = GetDlgItem(hwnd, IdEdit);
                        int len = (int)SendMessageW(e, WM_GETTEXTLENGTH, 0, 0);
                        var buf = new char[len + 1];
                        int n = GetWindowTextW(e, buf, buf.Length);
                        result = new string(buf, 0, n);
                        Interlocked.Exchange(ref _open, 0);
                        EndDialog(hwnd, IDOK);
                        return 1;
                    }
                    if (id == IDCANCEL)
                    {
                        Interlocked.Exchange(ref _open, 0);
                        EndDialog(hwnd, IDCANCEL);
                        return 1;
                    }
                    return 0;
            }
            return 0;
        };

        var template = BuildTemplate(string.IsNullOrEmpty(title) ? "Charu4" : title);
        var mem = Marshal.AllocHGlobal(template.Length);
        try
        {
            Marshal.Copy(template, 0, mem, template.Length);
            nint r = DialogBoxIndirectParamW(0, mem, 0, proc, 0);
            GC.KeepAlive(proc);
            return r == IDOK ? result : null;
        }
        finally
        {
            Marshal.FreeHGlobal(mem);
        }
    }

    private static void PlaceNearCursor(nint hwnd)
    {
        Native.GetCursorPos(out var pt);
        GetWindowRect(hwnd, out var rc);
        int w = rc.Right - rc.Left, h = rc.Bottom - rc.Top;
        var wa = ScreenHelper.WorkAreaAt(pt.X, pt.Y);
        int x = Math.Clamp(pt.X - w / 2, wa.Left, Math.Max(wa.Left, wa.Right - w));
        int y = Math.Clamp(pt.Y - h / 2, wa.Top, Math.Max(wa.Top, wa.Bottom - h));
        SetWindowPos(hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER);
    }

    /// <summary>DLGTEMPLATE + DLGITEMTEMPLATE x3 (エディット・OK・キャンセル) を組み立てる。単位はダイアログ単位。</summary>
    private static byte[] BuildTemplate(string title)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);

        w.Write(WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME | DS_SETFONT);
        w.Write(WS_EX_TOPMOST | WS_EX_TOOLWINDOW);
        w.Write((ushort)3);
        WriteRect(w, 0, 0, 230, 52);
        w.Write((ushort)0); // メニューなし
        w.Write((ushort)0); // 既定のダイアログクラス
        WriteString(w, title);
        w.Write((ushort)9);
        WriteString(w, "Yu Gothic UI");

        WriteItem(w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_BORDER | ES_AUTOHSCROLL, 7, 8, 216, 13, IdEdit, 0x0081, "");
        WriteItem(w, WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON, 119, 31, 50, 14, IDOK, 0x0080, "OK");
        WriteItem(w, WS_CHILD | WS_VISIBLE | WS_TABSTOP, 173, 31, 50, 14, IDCANCEL, 0x0080, "キャンセル");
        w.Flush();
        return ms.ToArray();
    }

    private static void WriteItem(BinaryWriter w, uint style, short x, short y, short cx, short cy, int id, ushort classAtom, string text)
    {
        while (w.BaseStream.Position % 4 != 0)
        {
            w.Write((byte)0);
        }
        w.Write(style);
        w.Write(0u);
        WriteRect(w, x, y, cx, cy);
        w.Write((ushort)id);
        w.Write((ushort)0xFFFF);
        w.Write(classAtom);
        WriteString(w, text);
        w.Write((ushort)0); // 作成データなし
    }

    private static void WriteRect(BinaryWriter w, short x, short y, short cx, short cy)
    {
        w.Write(x);
        w.Write(y);
        w.Write(cx);
        w.Write(cy);
    }

    private static void WriteString(BinaryWriter w, string s)
    {
        foreach (var c in s)
        {
            w.Write((ushort)c);
        }
        w.Write((ushort)0);
    }
}
