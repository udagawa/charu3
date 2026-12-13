using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>タスクトレイアイコン (Shell_NotifyIcon)。</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly nint _hwnd;
    private nint _icon;
    private string _tip = "Charu4";
    private bool _added;

    public TrayIcon(nint hwnd)
    {
        _hwnd = hwnd;
    }

    private Native.NOTIFYICONDATA Data(uint flags)
    {
        return new Native.NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<Native.NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = MessageWindow.WM_TRAY,
            hIcon = _icon,
            szTip = _tip,
            szInfo = "",
            szInfoTitle = "",
        };
    }

    public void Show(string iconName, string tip)
    {
        SetIcon(iconName);
        _tip = tip;
        var d = Data(Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP);
        _added = Native.Shell_NotifyIcon(Native.NIM_ADD, ref d);
    }

    /// <summary>エクスプローラー再起動時に再登録。</summary>
    public void Readd()
    {
        var d = Data(Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP);
        _added = Native.Shell_NotifyIcon(Native.NIM_ADD, ref d);
    }

    public void Update(string iconName, string tip)
    {
        SetIcon(iconName);
        _tip = tip.Length > 127 ? tip[..127] : tip;
        var d = Data(Native.NIF_ICON | Native.NIF_TIP);
        Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref d);
    }

    public void UpdateTip(string tip)
    {
        _tip = tip.Length > 127 ? tip[..127] : tip;
        var d = Data(Native.NIF_TIP);
        Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref d);
    }

    /// <summary>バルーン (トースト) 通知。</summary>
    public void Notify(string title, string message, bool error = false)
    {
        var d = Data(Native.NIF_INFO);
        d.szInfoTitle = title.Length > 63 ? title[..63] : title;
        d.szInfo = message.Length > 255 ? message[..255] : message;
        d.dwInfoFlags = error ? Native.NIIF_ERROR : Native.NIIF_INFO;
        Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref d);
    }

    private string? _iconName;

    /// <param name="name">埋め込みのアイコン名 (<see cref="AppIcons"/>)。</param>
    private void SetIcon(string name)
    {
        if (name == _iconName && _icon != 0)
        {
            return;
        }
        var old = _icon;
        int size = Native.GetSystemMetrics(49 /* SM_CXSMICON */);
        _icon = AppIcons.CreateHIcon(name, size);
        _iconName = name;
        if (old != 0)
        {
            Native.DestroyIcon(old);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var d = Data(0);
            Native.Shell_NotifyIcon(Native.NIM_DELETE, ref d);
            _added = false;
        }
        if (_icon != 0)
        {
            Native.DestroyIcon(_icon);
            _icon = 0;
        }
    }
}

/// <summary>Win32 ポップアップメニュー (トレイメニュー用)。</summary>
internal sealed class NativeMenu : IDisposable
{
    public nint Handle { get; } = Native.CreatePopupMenu();
    private readonly List<NativeMenu> _subs = new();

    public NativeMenu Item(int id, string text, bool enabled = true, bool isChecked = false)
    {
        uint f = Native.MF_STRING;
        if (!enabled)
        {
            f |= Native.MF_GRAYED;
        }
        if (isChecked)
        {
            f |= Native.MF_CHECKED;
        }
        Native.AppendMenu(Handle, f, (nuint)id, text);
        return this;
    }

    public NativeMenu Separator()
    {
        Native.AppendMenu(Handle, Native.MF_SEPARATOR, 0, null);
        return this;
    }

    public NativeMenu Sub(string text, Action<NativeMenu> build)
    {
        var sub = new NativeMenu();
        build(sub);
        _subs.Add(sub);
        Native.AppendMenu(Handle, Native.MF_POPUP, (nuint)sub.Handle, text);
        return this;
    }

    /// <summary>カーソル位置に表示し選択された ID を返す (0 = キャンセル)。</summary>
    public int Track(nint ownerHwnd)
    {
        Native.GetCursorPos(out var pt);
        Native.SetForegroundWindow(ownerHwnd);
        int id = Native.TrackPopupMenuEx(Handle, Native.TPM_RETURNCMD | Native.TPM_RIGHTBUTTON | Native.TPM_NONOTIFY, pt.X, pt.Y, ownerHwnd, 0);
        Native.PostMessage(ownerHwnd, Native.WM_NULL, 0, 0);
        return id;
    }

    public void Dispose()
    {
        // サブメニューは親の DestroyMenu で破棄される
        Native.DestroyMenu(Handle);
    }
}
