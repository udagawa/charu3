using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>
/// 低レベルキーボードフック。修飾キー (Shift/Ctrl/Alt) を単独で押して離したことを通知する
/// (旧 Win98 用フック DLL の代替。修飾キー 2 度押しの検出に使う)。
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    private readonly Native.LowLevelKeyboardProc _proc;
    private nint _hook;
    private int _pendingModifier;

    /// <summary>単独で押して離された修飾キー (VK_SHIFT / VK_CONTROL / VK_MENU)。</summary>
    public event Action<int>? ModifierTapped;

    public KeyboardHook()
    {
        _proc = HookProc;
    }

    public bool IsInstalled => _hook != 0;

    public void Install()
    {
        if (_hook == 0)
        {
            _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _proc, Native.GetModuleHandle(null), 0);
        }
    }

    public void Uninstall()
    {
        if (_hook != 0)
        {
            Native.UnhookWindowsHookEx(_hook);
            _hook = 0;
        }
    }

    private static int Normalize(uint vk)
    {
        return vk switch
        {
            0x10 or 0xA0 or 0xA1 => Native.VK_SHIFT,
            0x11 or 0xA2 or 0xA3 => Native.VK_CONTROL,
            0x12 or 0xA4 or 0xA5 => Native.VK_MENU,
            _ => 0,
        };
    }

    private nint HookProc(int nCode, nuint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            bool injected = (k.flags & 0x10) != 0; // LLKHF_INJECTED: 自分で送ったキーは無視
            if (!injected)
            {
                uint msg = (uint)wParam;
                int mod = Normalize(k.vkCode);
                if (msg is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN)
                {
                    if (mod != 0)
                    {
                        if (_pendingModifier == 0)
                        {
                            _pendingModifier = mod;
                        }
                        else if (_pendingModifier != mod)
                        {
                            _pendingModifier = -1; // 修飾キーの組み合わせは対象外
                        }
                    }
                    else
                    {
                        _pendingModifier = -1;
                    }
                }
                else if (msg is Native.WM_KEYUP or Native.WM_SYSKEYUP)
                {
                    if (mod != 0 && _pendingModifier == mod)
                    {
                        _pendingModifier = 0;
                        try
                        {
                            ModifierTapped?.Invoke(mod);
                        }
                        catch (Exception ex)
                        {
                            Log.Error("KeyboardHook", ex);
                        }
                    }
                    else if (mod != 0 && !Native.IsKeyDown(Native.VK_SHIFT) && !Native.IsKeyDown(Native.VK_CONTROL) && !Native.IsKeyDown(Native.VK_MENU))
                    {
                        _pendingModifier = 0;
                    }
                }
            }
        }
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        Uninstall();
    }
}
