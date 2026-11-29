using Charu4.Core.Settings;

namespace Charu4.Interop;

/// <summary>RegisterHotKey の管理。ID ごとに登録状態を保持する。</summary>
internal sealed class HotKeyManager : IDisposable
{
    public const int Popup = 1;
    public const int Fifo = 2;
    public const int Paste = 3;
    /// <summary>マクロ実行中だけ登録する Esc (中止)。</summary>
    public const int CancelMacro = 4;
    public const int ItemBase = 100;

    private readonly nint _hwnd;
    private readonly HashSet<int> _registered = new();

    public HotKeyManager(nint hwnd)
    {
        _hwnd = hwnd;
    }

    public bool Register(int id, HotKeyModifiers mod, uint vk, bool noRepeat = true)
    {
        Unregister(id);
        if (vk == 0)
        {
            return false;
        }
        uint m = (uint)mod;
        if (noRepeat)
        {
            m |= Native.MOD_NOREPEAT;
        }
        bool ok = Native.RegisterHotKey(_hwnd, id, m, vk);
        if (ok)
        {
            _registered.Add(id);
        }
        else
        {
            Log.Info($"RegisterHotKey 失敗 id={id} mod={mod} vk=0x{vk:X2}");
        }
        return ok;
    }

    public void Unregister(int id)
    {
        if (_registered.Remove(id))
        {
            Native.UnregisterHotKey(_hwnd, id);
        }
    }

    public bool IsRegistered(int id)
    {
        return _registered.Contains(id);
    }

    public void UnregisterItems()
    {
        foreach (var id in _registered.Where(i => i >= ItemBase).ToList())
        {
            Unregister(id);
        }
    }

    public void Dispose()
    {
        foreach (var id in _registered.ToList())
        {
            Unregister(id);
        }
    }
}
