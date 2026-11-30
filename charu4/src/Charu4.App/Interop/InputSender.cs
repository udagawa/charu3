using System.Runtime.InteropServices;
using Charu4.Core.Macro;
using Charu4.Core.Settings;

namespace Charu4.Interop;

/// <summary>キー入力の送出 (旧 keyUpDown / keyUpDownC2 / keyUpDownMessage / execKeyMacro)。</summary>
internal static class InputSender
{
    [Flags]
    public enum Phase
    {
        Down = 1,
        Up = 2,
        Both = Down | Up,
    }

    private static readonly int InputSize = Marshal.SizeOf<Native.INPUT>();

    private static Native.INPUT Key(int vk, bool up, bool extended)
    {
        uint flags = 0;
        if (up)
        {
            flags |= Native.KEYEVENTF_KEYUP;
        }
        if (extended)
        {
            flags |= Native.KEYEVENTF_EXTENDEDKEY;
        }
        return new Native.INPUT
        {
            type = Native.INPUT_KEYBOARD,
            u = new Native.InputUnion
            {
                ki = new Native.KEYBDINPUT
                {
                    wVk = (ushort)vk,
                    wScan = (ushort)Native.MapVirtualKey((uint)vk, 0),
                    dwFlags = flags,
                },
            },
        };
    }

    private static void Send(List<Native.INPUT> inputs)
    {
        if (inputs.Count > 0)
        {
            Native.SendInput((uint)inputs.Count, inputs.ToArray(), InputSize);
        }
    }

    private static IEnumerable<int> ModVks(HotKeyModifiers mod)
    {
        if (mod.HasFlag(HotKeyModifiers.Alt))
        {
            yield return Native.VK_MENU;
        }
        if (mod.HasFlag(HotKeyModifiers.Control))
        {
            yield return Native.VK_CONTROL;
        }
        if (mod.HasFlag(HotKeyModifiers.Shift))
        {
            yield return Native.VK_SHIFT;
        }
        if (mod.HasFlag(HotKeyModifiers.Win))
        {
            yield return Native.VK_LWIN;
        }
    }

    /// <summary>修飾キー付きでキーを押す/離す (イベント方式)。</summary>
    public static void KeyUpDown(HotKeyModifiers mod, int vk, Phase phase)
    {
        var list = new List<Native.INPUT>();
        bool ext = IsExtendedKey(vk);
        if (phase.HasFlag(Phase.Down))
        {
            foreach (var m in ModVks(mod))
            {
                list.Add(Key(m, false, false));
            }
            list.Add(Key(vk, false, ext));
        }
        if (phase.HasFlag(Phase.Up))
        {
            list.Add(Key(vk, true, ext));
            foreach (var m in ModVks(mod).Reverse())
            {
                list.Add(Key(m, true, false));
            }
        }
        Send(list);
    }

    /// <summary>SendMessage で WM_KEYDOWN/UP を送る (旧 keyUpDownMessage)。</summary>
    public static void KeyUpDownMessage(HotKeyModifiers mod, int vk, Phase phase, nint hWnd)
    {
        if (hWnd == 0)
        {
            return;
        }
        if (phase.HasFlag(Phase.Down))
        {
            foreach (var m in ModVks(mod))
            {
                Native.SendMessage(hWnd, Native.WM_KEYDOWN, (nuint)m, 1);
            }
            Native.SendMessage(hWnd, Native.WM_KEYDOWN, (nuint)vk, 1);
        }
        if (phase.HasFlag(Phase.Up))
        {
            Native.SendMessage(hWnd, Native.WM_KEYUP, (nuint)vk, 1);
            foreach (var m in ModVks(mod))
            {
                Native.SendMessage(hWnd, Native.WM_KEYUP, (nuint)m, 1);
            }
        }
    }

    /// <summary>キーマクロ ("キー,キー;回数;待ち") を実行 (旧 execKeyMacro)。</summary>
    public static void ExecKeyMacro(string text)
    {
        var km = KeyMacro.Parse(text);
        var keys = km.Keys.Where(k => k > 0).ToList();
        var list = new List<Native.INPUT>();
        for (int n = 0; n < km.Count; n++)
        {
            foreach (var k in keys)
            {
                list.Add(Key(k, false, IsExtendedKey(k)));
            }
            // 修飾キー以外は押しっぱなしにせず都度離す (自動リピート扱いを避ける)
            foreach (var k in keys.Where(k => !IsModifier(k)).Reverse())
            {
                list.Add(Key(k, true, IsExtendedKey(k)));
            }
        }
        foreach (var k in keys.Where(IsModifier).Reverse())
        {
            list.Add(Key(k, true, false));
        }
        Send(list);
        if (km.SleepMs > 0)
        {
            Thread.Sleep(km.SleepMs);
        }
    }

    /// <summary>押されたままの修飾キーを離す。</summary>
    public static void ReleaseModifiers()
    {
        var list = new List<Native.INPUT>();
        foreach (var vk in new[] { Native.VK_LCONTROL, Native.VK_RCONTROL, Native.VK_LSHIFT, Native.VK_RSHIFT, Native.VK_LMENU, Native.VK_RMENU, Native.VK_LWIN, Native.VK_RWIN })
        {
            if (Native.IsKeyDown(vk))
            {
                list.Add(Key(vk, true, vk is Native.VK_RCONTROL or Native.VK_RMENU or Native.VK_LWIN or Native.VK_RWIN));
            }
        }
        Send(list);
    }

    /// <summary>割り当てのない仮想キー (AutoHotkey の MenuMaskKey と同じ vkE8)。</summary>
    private const int VK_MASK = 0xE8;

    /// <summary>
    /// Alt / Win が押されていたら、割り当てのないキーを 1 回押して離す。
    /// Alt (Win) を単独で押して離したとみなされず、前面のアプリのメニュー (スタートメニュー) が開かなくなる。
    /// </summary>
    public static void MaskMenuKey()
    {
        if (Native.IsKeyDown(Native.VK_MENU) || Native.IsKeyDown(Native.VK_LWIN) || Native.IsKeyDown(Native.VK_RWIN))
        {
            Send([Key(VK_MASK, false, false), Key(VK_MASK, true, false)]);
        }
    }

    /// <summary>
    /// SetForegroundWindow の制限を外すため Alt を押して離す。間に割り当てのないキーを挟み、
    /// 前面のアプリがメニューを開かないようにする。Alt を押したままなら押した状態に戻す。
    /// </summary>
    public static void TapAltMasked()
    {
        bool held = Native.IsKeyDown(Native.VK_MENU);
        var list = new List<Native.INPUT>
        {
            Key(Native.VK_MENU, false, false),
            Key(VK_MASK, false, false),
            Key(VK_MASK, true, false),
            Key(Native.VK_MENU, true, false),
        };
        if (held)
        {
            list.Add(Key(Native.VK_MENU, false, false));
        }
        Send(list);
    }

    /// <summary>修飾キー・Enter・指定キーが離されるまで待つ (最大 timeoutMs)。</summary>
    public static void WaitKeysReleased(int extraVk = 0, int timeoutMs = 3000)
    {
        var until = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < until)
        {
            bool down = Native.IsKeyDown(Native.VK_MENU) || Native.IsKeyDown(Native.VK_CONTROL)
                || Native.IsKeyDown(Native.VK_SHIFT) || Native.IsKeyDown(Native.VK_RETURN)
                || Native.IsKeyDown(Native.VK_LWIN) || Native.IsKeyDown(Native.VK_RWIN)
                || (extraVk > 0 && Native.IsKeyDown(extraVk));
            if (!down)
            {
                return;
            }
            Thread.Sleep(30);
        }
    }

    private static bool IsModifier(int vk)
    {
        return vk is Native.VK_SHIFT or Native.VK_CONTROL or Native.VK_MENU or Native.VK_LWIN or Native.VK_RWIN
            or >= Native.VK_LSHIFT and <= Native.VK_RMENU;
    }

    private static bool IsExtendedKey(int vk)
    {
        // 矢印・Ins/Del/Home/End/PgUp/PgDn・NumLock・テンキー / ・Win・Apps
        return vk is >= 0x21 and <= 0x28 or 0x2D or 0x2E or 0x90 or 0x6F or 0x5B or 0x5C or 0x5D or 0x2C;
    }
}
