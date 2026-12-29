using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>設定画面・設定ファイル・履歴の記録条件・貼り付け方式 (MANUAL-TEST.md の SET / HK / HIS / PST)。</summary>
[Collection(E2ECollection.Name)]
public class SettingsTests
{
    private static string Toml(AppSession s) => File.ReadAllText(Path.Combine(s.Dir, "Charu4.toml"));

    /// <summary>ポップアップのメニューから設定画面を開き、page のページを表示する。</summary>
    private static Window OpenSettings(AppSession s, string page)
    {
        new PopupView(s, s.OpenPopup());
        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "設定");
        var dlg = s.WaitWindow("Charu4 の設定");
        var item = dlg.FindFirstDescendant(cf => cf.ByControlType(ControlType.ListItem).And(cf.ByName(page)));
        Assert.NotNull(item);
        item!.AsListBoxItem().Select();
        Thread.Sleep(300);
        return dlg;
    }

    /// <summary>HK-04 / SET-11 / SET-12: 設定画面でポップアップキーを変えると、すぐ新しいキーで開く。ストックモードキーは Back で解除。</summary>
    [UiFact]
    public void ChangeHotKey_InSettings()
    {
        using var s = new AppSession(TestData.Items(("alpha", "a")));
        var dlg = OpenSettings(s, "ポップアップ");
        var boxes = dlg.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit));
        Assert.True(boxes.Length >= 2, "ホットキーの入力欄がありません");
        Assert.Equal("Ctrl+Shift+Alt+F23", boxes[0].AsTextBox().Text);

        boxes[0].Focus();
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F17);
        Assert.Equal("Ctrl+Shift+Alt+F17", boxes[0].AsTextBox().Text);
        boxes[1].Focus();
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.F5);
        Assert.Equal("Ctrl+Alt+F5", boxes[1].AsTextBox().Text);
        AppSession.PressVk(0x08, extended: false); // Back で解除
        Assert.Equal("", boxes[1].AsTextBox().Text);
        AppSession.ClickButton(dlg, "OK");
        Assert.True(AppSession.WaitHidden(dlg));

        // ポップアップに戻る (SET-12)。新しいキーで閉じられる
        var popup = s.FindPopup();
        Assert.NotNull(popup);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F17);
        Assert.True(AppSession.WaitHidden(popup!), "新しいキーで閉じません");
        s.WaitIdle();

        // 古いキーでは開かず、新しいキーで開く
        AppSession.PressPopupHotKey();
        Thread.Sleep(1000);
        Assert.Null(s.FindPopup());
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F17);
        Assert.NotNull(Retry.WhileNull(s.FindPopup, TimeSpan.FromSeconds(5)).Result);
        AppSession.Press(VirtualKeyShort.ESCAPE);

        var toml = Toml(s);
        Assert.Contains("hotkey = \"Ctrl+Shift+Alt+F17\"", toml);
        Assert.Contains("stock_key = \"\"\n", toml);
        s.AssertNoErrorInLog();
    }

    /// <summary>TR-07 / TR-09: claude を確認できたときだけ翻訳をオンにできる。言語の重なるキーは警告し、キーを空にすると自動で決まる。</summary>
    [UiFact]
    public void TranslateLanguages_InSettings()
    {
        var dir = Directory.CreateTempSubdirectory("charu4-uitest-claude").FullName;
        var cmd = Path.Combine(dir, "claude.cmd"); // 偽の claude。out.json ができるまでは失敗する
        File.WriteAllText(cmd, "@echo off\r\nfindstr \"^\" > nul\r\ntype \"%~dp0out.json\"\r\n");
        using var s = new AppSession(TestData.Items(("alpha", "a")), $"[translate]\ncommand = '{cmd}'\n[[translate.language]]\nname = \"English\"\nkey = \"E\"");
        var dlg = OpenSettings(s, "翻訳");
        void WaitResult(string text)
        {
            Assert.True(Retry.WhileFalse(() => dlg.FindFirstDescendant(cf => cf.ByAutomationId("TranslateCheckResult"))?.Name.Contains(text) == true, TimeSpan.FromSeconds(10)).Result, text);
        }
        var enabled = dlg.FindFirstDescendant(cf => cf.ByName("翻訳を使う"))!.AsCheckBox();
        Assert.False(enabled.IsChecked); // 既定はオフ
        enabled.Toggle();
        WaitResult("オンにできませんでした");
        Assert.False(enabled.IsChecked);
        File.WriteAllText(Path.Combine(dir, "out.json"),
            """{"type":"result","is_error":false,"result":"{\"results\":[{\"id\":1,\"translations\":[\"OK\"]}]}"}""");
        enabled.Toggle();
        WaitResult("確認しました");
        Assert.True(enabled.IsChecked);
        AppSession.ClickButton(dlg, "言語を追加");
        var names = dlg.FindAllDescendants(cf => cf.ByName("言語名"));
        var keys = dlg.FindAllDescendants(cf => cf.ByName("言語のキー"));
        Assert.Equal(2, names.Length);
        names[1].AsTextBox().Text = "French";
        keys[1].AsTextBox().Text = "E";
        Assert.NotNull(Retry.WhileNull(() => dlg.FindFirstDescendant(cf => cf.ByAutomationId("TranslateKeyWarning")), TimeSpan.FromSeconds(3)).Result);
        keys[1].AsTextBox().Text = "";
        AppSession.ClickButton(dlg, "OK");
        Assert.True(AppSession.WaitHidden(dlg));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        Assert.Contains("\nenabled = true\n", Toml(s));
        Assert.Contains("[[translate.language]]\nname = \"French\"\nkey = \"F\"", Toml(s));
        s.AssertNoErrorInLog();
    }

    /// <summary>SET-02 / SET-03 / PST-01 / PST-03: OK で保存して反映、キャンセルでは変わらない。</summary>
    [UiFact]
    public void Checkbox_OkSaves_CancelDiscards()
    {
        using var s = new AppSession(TestData.Items(("alpha", "alpha text")));
        Assert.Contains("to_clipboard = true", Toml(s));
        Assert.Contains("record_image = true", Toml(s));

        // 既定 (オン) では貼り付けた文字列がクリップボードに残る (PST-03)
        using var target = new TargetWindow();
        target.SetClipboard("元の内容");
        target.Activate();
        s.Paste("alpha");
        s.AssertText(target, "alpha text");
        s.WaitIdle();
        Assert.Equal("alpha text", target.GetClipboard());

        // キャンセル (SET-03)
        var dlg = OpenSettings(s, "一般");
        dlg.FindFirstDescendant(cf => cf.ByName("コピーした画像も履歴に記録する"))!.AsCheckBox().Toggle();
        AppSession.ClickButton(dlg, "キャンセル");
        Assert.True(AppSession.WaitHidden(dlg));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        Assert.Contains("record_image = true", Toml(s));

        // OK (SET-02) → 「リストから選んだ文字列をクリップボードにも残す」をオフにすると元に戻る (PST-01)
        dlg = OpenSettings(s, "一般");
        dlg.FindFirstDescendant(cf => cf.ByName("リストから選んだ文字列をクリップボードにも残す"))!.AsCheckBox().Toggle();
        AppSession.ClickButton(dlg, "OK");
        Assert.True(AppSession.WaitHidden(dlg));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        Assert.True(Retry.WhileFalse(() => Toml(s).Contains("to_clipboard = false"), TimeSpan.FromSeconds(3)).Result);

        target.Text = "";
        target.SetClipboard("元の内容");
        target.Activate();
        s.Paste("alpha");
        s.AssertText(target, "alpha text");
        s.WaitIdle();
        Assert.True(Retry.WhileFalse(() => target.GetClipboard() == "元の内容", TimeSpan.FromSeconds(3)).Result,
            $"クリップボードが元に戻りません: {target.GetClipboard()}");
        s.AssertNoErrorInLog();
    }

    /// <summary>SET-07 / SET-09 / HK-05: 設定ファイルを手で編集 (アプリのキー設定・テンプレートの追加・登録できないキー)。</summary>
    [UiFact]
    public void SettingsFileEdits()
    {
        // テスト側で先に登録しておき、本体のストックモードキーと衝突させる
        Assert.True(RegisterHotKey(0, 0x7777, 0x0002 | 0x0001 | 0x0004, 0x7F /* F16 */), "テスト側でホットキーを登録できません");
        try
        {
            using var s = new AppSession(TestData.Items(("alpha", "a")),
                "[popup]\nstock_key = \"Ctrl+Alt+Shift+F16\"\n[[app]]\ntitle = \"UiTestApp\"\nmatch = \"Include\"\npaste = \"Ctrl+V\"\n[[template.macro]]\nname = \"テスト\"\ntarget = \"data\"\ntext = \"テスト本文\""); // gitleaks:allow (ホットキーの設定)
            s.WaitLog("RegisterHotKey 失敗"); // HK-05

            var dlg = OpenSettings(s, "キー設定");
            dlg.FindFirstDescendant(cf => cf.ByControlType(ControlType.TabItem).And(cf.ByName("アプリごとの設定")))!.AsTabItem().Select();
            Thread.Sleep(300);
            var list = dlg.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem)).Select(e => e.Name).ToArray();
            Assert.Contains(list, n => n.StartsWith("UiTestApp  (含む)", StringComparison.Ordinal));
            AppSession.ClickButton(dlg, "キャンセル");
            Assert.True(AppSession.WaitHidden(dlg));

            // テンプレート (SET-09)
            AppSession.PressApps();
            AppSession.InvokeMenuItem(s.WaitContextMenu(), "データを追加");
            var edit = s.WaitWindow("データの追加");
            var combo = edit.FindFirstDescendant(cf => cf.ByAutomationId("MacroTemplateCombo"))!.AsComboBox();
            combo.Expand();
            Thread.Sleep(300);
            // テンプレートの後ろにプラグインの項目が並ぶ
            var item = combo.Items.FirstOrDefault(i => i.Name == "テスト");
            Assert.True(item is not null, "テンプレート「テスト」がありません: " + string.Join(", ", combo.Items.Select(i => i.Name)));
            item!.Select();
            combo.Collapse();
            Assert.True(Retry.WhileFalse(() => edit.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text.Contains("テスト本文"),
                TimeSpan.FromSeconds(3)).Result, "テンプレートが入りません");
            AppSession.ClickButton(edit, "キャンセル");
            s.AssertNoErrorInLog();
        }
        finally
        {
            UnregisterHotKey(0, 0x7777);
        }
    }

    /// <summary>HIS-14 / HIS-15: 最大サイズ (全体・アプリごと)。</summary>
    [UiFact]
    public void HistoryLimit()
    {
        using var s = new AppSession(TestData.Build(b => b.HistoryFolder()),
            "[keys]\nhistory_limit = 1\n[[app]]\ntitle = \"Charu4 UiTest Target\"\nmatch = \"Include\"\nhistory_limit = 0");
        using var target = new TargetWindow();
        using var other = new OtherWindow();

        // 全体の最大 1 KB: 1,100 文字 (2 KB 超) は記録しない
        other.Activate();
        target.SetClipboard(new string('x', 1100));
        Thread.Sleep(400);
        target.SetClipboard("short");
        Thread.Sleep(400);
        // アプリごとの最大 0: 貼り付け先ウィンドウが前面のときのコピーは記録しない
        target.Activate();
        target.SetClipboard("from target");
        Thread.Sleep(400);

        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["short"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>HIS-16 / HIS-17 / HIS-18: パスワードマネージャーの除外形式・ポップアップ表示中は記録しない。</summary>
    [UiFact]
    public void HistoryExclusions()
    {
        using var s = new AppSession(TestData.Build(b => b.HistoryFolder()));
        using var target = new TargetWindow();
        target.SetClipboard("secret-123", "ExcludeClipboardContentFromMonitorProcessing", [0]);
        Thread.Sleep(400);
        target.SetClipboard("secret-456", "CanIncludeInClipboardHistory", [0, 0, 0, 0]);
        Thread.Sleep(400);
        target.SetClipboard("normal-123");
        Thread.Sleep(400);

        var p = new PopupView(s, s.OpenPopup());
        // 表示中のコピーは記録しない (HIS-18)
        target.SetClipboard("while popup");
        Thread.Sleep(400);
        Assert.Equal(["normal-123"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["normal-123"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.DoesNotContain("secret", s.ReadLog()); // SEC-03
        s.AssertNoErrorInLog();
    }

    /// <summary>PST-07 / PST-08: アプリ設定が 2 件一致すると 2 回貼る。メッセージ送信 (WM_PASTE / WM_COPY)。</summary>
    [UiFact]
    public void PasteMethods()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("plain", "P");
            b.Item("tsel", "<charuMACRO>「$SEL」</charuMACRO>");
        }), "[general]\nselection_by_uia = false\n[keys]\nmethod = \"Message\"\n[[app]]\ntitle = \"UiTest Target\"\nmatch = \"Include\"\n[[app]]\ntitle = \"Charu4 UiTest\"\nmatch = \"Forward\"");
        using var target = new TargetWindow();
        target.Activate();
        s.Paste("plain");
        s.AssertText(target, "PP"); // 2 件一致 → 2 回 (アプリ設定はキー送信)
        s.WaitIdle();
        s.AssertNoErrorInLog();
    }

    /// <summary>PST-08: 標準の送信方法をメッセージ送信にしても貼り付け・選択文字列の取得ができる。</summary>
    [UiFact]
    public void MessageMethod()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("plain", "P");
            b.Item("tsel", "<charuMACRO>「$SEL」</charuMACRO>");
        }), "[general]\nselection_by_uia = false\n[keys]\nmethod = \"Message\"");
        using var target = new TargetWindow();
        target.Activate();
        s.Paste("plain");
        s.AssertText(target, "P");
        s.WaitIdle();
        target.Text = "xx abc yy";
        target.Activate();
        target.Select(3, 3);
        s.Paste("tsel");
        s.AssertText(target, "xx 「abc」 yy");
        s.AssertNoErrorInLog();
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint mod, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint hwnd, int id);
}

/// <summary>貼り付け先とは別のウィンドウ (アプリごとの設定が一致しないタイトル)。</summary>
public sealed class OtherWindow : IDisposable
{
    private readonly TargetWindow _w = new("Charu4 Other Window");

    public void Activate() => _w.Activate();

    public void Dispose() => _w.Dispose();
}
