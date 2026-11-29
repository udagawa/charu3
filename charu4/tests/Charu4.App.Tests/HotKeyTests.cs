using Charu4.Core.Settings;
using Charu4.Interop;

namespace Charu4.App.Tests;

/// <summary>ホットキーの登録・衝突・押したときの通知。</summary>
[Collection(DesktopCollection.Name)]
public class HotKeyTests
{
    // 普段使われない組み合わせ (Ctrl+Alt+Shift+F24)
    private const HotKeyModifiers Mod = HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift;
    private const uint Vk = 0x87; // VK_F24

    [Fact]
    public void Register_Conflict_Unregister()
    {
        using var ui = new UiThread();
        var (w1, w2, h1, h2) = ui.Invoke(() =>
        {
            var a = new MessageWindow();
            var b = new MessageWindow();
            return (a, b, new HotKeyManager(a.Handle), new HotKeyManager(b.Handle));
        });
        try
        {
            ui.Invoke(() =>
            {
                Assert.True(h1.Register(HotKeyManager.Popup, Mod, Vk));
                Assert.True(h1.IsRegistered(HotKeyManager.Popup));
                // 他 (別のアプリ等) が使っているキーは登録できない
                Assert.False(h2.Register(HotKeyManager.Popup, Mod, Vk));
                h1.Unregister(HotKeyManager.Popup);
                Assert.False(h1.IsRegistered(HotKeyManager.Popup));
                Assert.True(h2.Register(HotKeyManager.Popup, Mod, Vk));
                Assert.False(h1.Register(HotKeyManager.Fifo, Mod, 0)); // キー未設定
            });
        }
        finally
        {
            ui.Invoke(() =>
            {
                h1.Dispose();
                h2.Dispose();
                w1.Dispose();
                w2.Dispose();
            });
        }
    }

    [UiFact]
    public void Pressed_RaisesHotKeyEvent()
    {
        using var ui = new UiThread();
        int received = -1;
        var (w, h) = ui.Invoke(() =>
        {
            var win = new MessageWindow();
            win.HotKey += id => Volatile.Write(ref received, id);
            var mgr = new HotKeyManager(win.Handle);
            Assert.True(mgr.Register(HotKeyManager.ItemBase + 7, Mod, Vk));
            return (win, mgr);
        });
        try
        {
            InputSender.KeyUpDown(Mod, (int)Vk, InputSender.Phase.Both);
            Assert.True(TestEdit.WaitUntil(() => Volatile.Read(ref received) == HotKeyManager.ItemBase + 7), "WM_HOTKEY が届きません");
        }
        finally
        {
            ui.Invoke(() =>
            {
                h.Dispose();
                w.Dispose();
            });
        }
    }
}
