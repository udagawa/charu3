using Charu4.Core.Settings;
using Charu4.Interop;

namespace Charu4.App.Tests;

/// <summary>貼り付け・選択文字列の取得・キー送信。実際の EDIT コントロールに対して行う。</summary>
[Collection(DesktopCollection.Name)]
public class PasteTests
{
    private readonly ClipboardService _clip;

    public PasteTests(ClipboardGuard guard)
    {
        _clip = guard.Clipboard();
    }

    /// <summary>送信方法「メッセージ」(WM_PASTE) での貼り付け。フォーカス不要なので常に実行する。</summary>
    [DesktopFact]
    public void Paste_ByMessage()
    {
        using var edit = new TestEdit(visible: false);
        Assert.True(_clip.SetText("メッセージで貼り付け"));
        Native.PostMessage(edit.Hwnd, W.WM_PASTE, 0, 0);
        Assert.True(TestEdit.WaitUntil(() => edit.Text == "メッセージで貼り付け"), $"実際: {edit.Text}");
    }

    /// <summary>送信方法「キー」(SendInput の Ctrl+V) での貼り付け。</summary>
    [UiFact]
    public void Paste_ByCtrlV()
    {
        using var edit = new TestEdit(visible: true);
        edit.Activate();
        Assert.True(_clip.SetText("Ctrl+V で貼り付け"));
        InputSender.KeyUpDown(HotKeyModifiers.Control, 'V', InputSender.Phase.Both);
        Assert.True(TestEdit.WaitUntil(() => edit.Text == "Ctrl+V で貼り付け"), $"実際: {edit.Text}");
    }

    /// <summary>Charu2Pro 互換の送信方法。</summary>
    [UiFact]
    public void Paste_ByCharu2ProMode()
    {
        using var edit = new TestEdit(visible: true);
        edit.Activate();
        Assert.True(_clip.SetText("Charu2Pro"));
        InputSender.KeyUpDown(HotKeyModifiers.Control, 'V', InputSender.Phase.Both, charu2Mode: true);
        Assert.True(TestEdit.WaitUntil(() => edit.Text == "Charu2Pro"), $"実際: {edit.Text}");
    }

    /// <summary>キーマクロ (BeforKey 等で使う書式) で行を選択してから貼り付ける。</summary>
    [UiFact]
    public void KeyMacro_SelectLineThenPaste()
    {
        using var edit = new TestEdit(visible: true);
        edit.Text = "消える文字列";
        edit.Activate();
        edit.Select(6, 6); // 行末にキャレット
        // 標準の EDIT は Ctrl+A の全選択に対応していないので Shift+Home で選択する
        InputSender.ExecKeyMacro("shift,home");
        Assert.True(_clip.SetText("置き換え"));
        InputSender.KeyUpDown(HotKeyModifiers.Control, 'V', InputSender.Phase.Both);
        Assert.True(TestEdit.WaitUntil(() => edit.Text == "置き換え"), $"実際: {edit.Text}");
    }

    /// <summary>$SEL の従来方式: コピーキー (Ctrl+C) を送ってクリップボードから読む。</summary>
    [UiFact]
    public void Selection_ByCopyKey()
    {
        using var edit = new TestEdit(visible: true);
        edit.Text = "hello world";
        edit.Select(6, 11);
        edit.Activate();
        _clip.SetText("");
        InputSender.KeyUpDown(HotKeyModifiers.Control, 'C', InputSender.Phase.Both);
        Assert.True(TestEdit.WaitUntil(() => _clip.GetText() == "world"), $"実際: {_clip.GetText()}");
    }

    /// <summary>$SEL の UI Automation 方式 (I6)。キーを送らずに選択文字列を読む。</summary>
    [UiFact]
    public void Selection_ByUiAutomation()
    {
        using var edit = new TestEdit(visible: true);
        edit.Text = "1 行目\r\n選択した文字列\r\n3 行目";
        edit.Activate();
        edit.Select(6, 13);
        Assert.True(UiaSelection.TryGet(3000, out var sel), $"UI Automation で取得できません: {UiaSelection.LastFailure}");
        Assert.Equal("選択した文字列", sel);
    }

    [Fact]
    public void UiaSelection_NormalizesNewlines()
    {
        Assert.Equal("a\r\nb\r\nc\r\nd", UiaSelection.NormalizeNewlines("a\rb\nc\r\nd"));
    }
}
