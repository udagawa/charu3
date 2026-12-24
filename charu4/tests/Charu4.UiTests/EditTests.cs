using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>ポップアップでの編集: メニュー・データの追加・名前の変更・削除 (MANUAL-TEST.md の MENU / EDIT / POP)。</summary>
[Collection(E2ECollection.Name)]
public class EditTests
{
    private static readonly (string, string)[] Items =
    [
        ("alpha", "alpha text"),
        ("beta", "beta text"),
        ("gamma", "gamma text"),
    ];

    /// <summary>MENU-01: アプリケーションキー・Alt 単独・Shift+F10 でメニュー。メニュー表示中にポップアップは閉じない。</summary>
    [UiFact]
    public void ContextMenu_Items_AndKeys()
    {
        using var s = new AppSession(TestData.Items(Items));
        var p = new PopupView(s, s.OpenPopup());
        p.Get("alpha").Select();
        p.WaitSelected("alpha");

        AppSession.PressApps();
        var menu = s.WaitContextMenu();
        string[] expected =
        [
            "アイコンを変更", "項目処理", "複数ペースト", "データを追加", "新規フォルダを作る", "データをコピー", "データを貼り付け",
            "削除", "フォルダの内容をクリア", "削除を元に戻す", "名前の変更", "設定", "プロパティ",
        ];
        var names = AppSession.MenuItemNames(menu);
        Assert.Equal(expected.Length, names.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.StartsWith(expected[i], names[i]);
        }
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.NotNull(s.FindPopup());

        // Alt 単独
        AppSession.PressAlt();
        s.WaitContextMenu();
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.NotNull(s.FindPopup());

        // Shift+F10
        AppSession.Chord(VirtualKeyShort.SHIFT, VirtualKeyShort.F10);
        s.WaitContextMenu();
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.NotNull(s.FindPopup());
        p.WaitFocus("alpha");
        s.AssertNoErrorInLog();
    }

    /// <summary>EDIT-01 / EDIT-02 / EDIT-09 / MENU-07: データの追加 (名前は本文から自動・空は警告・拡張マクロの警告)。</summary>
    [UiFact]
    public void AddData_Dialog()
    {
        using var s = new AppSession(TestData.Items(Items));
        var p = new PopupView(s, s.OpenPopup());
        p.Get("beta").Select();
        p.WaitSelected("beta");

        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "データを追加");
        var dlg = s.WaitWindow("データの追加");
        var ok = dlg.FindFirstDescendant(cf => cf.ByAutomationId("OkButton"))!.AsButton();
        Assert.Equal("追加", ok.Name);

        // 空のまま追加 → 警告 (EDIT-02)
        ok.Invoke();
        var (box, text) = s.WaitMessageBox();
        Assert.Contains("テキストを入力してください。", text);
        AppSession.ClickButton(box, "OK");

        // 拡張マクロの警告 (EDIT-09)
        var macro = dlg.FindFirstDescendant(cf => cf.ByAutomationId("MacroBox"))!.AsTextBox();
        macro.Text = "Count=5\r\nMvoe=yes\r\nNumber=1\r\nHotKey=alt*2\r\nBeforKey=foo\r\nabc";
        var warnings = dlg.FindFirstDescendant(cf => cf.ByAutomationId("MacroWarnings"))!;
        Assert.True(Retry.WhileFalse(() => warnings.Name.Contains("abc"), TimeSpan.FromSeconds(3)).Result, $"警告が出ません: {warnings.Name}");
        foreach (var w in new[]
        {
            "Count は履歴フォルダでのみ有効です", "不明なキー「Mvoe」です。Move のことですか?", "Number は廃止しました",
            "修飾キー 2 度押し (ALT*2 など) は廃止しました", "不明なキー名: foo", "「キー=値」の形式ではありません (abc)",
        })
        {
            Assert.Contains(w, warnings.Name);
        }
        macro.Text = "";

        // 本文だけ入れて追加 → 名前は本文から自動。閉じたフォルダ/項目を選んでいたので、その直後に入る (MENU-07)
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text = "テスト本文1";
        ok.Invoke();
        Assert.True(AppSession.WaitHidden(dlg), "ダイアログが閉じません");
        p.WaitSelected("テスト本文1");
        Assert.Equal(["History", "alpha", "beta", "テスト本文1", "gamma"], p.RootTitles());
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-12: F2 で名前の変更 (Enter で確定、Esc で取り消し)。</summary>
    [UiFact]
    public void F2_Rename()
    {
        using var s = new AppSession(TestData.Items(Items));
        var p = new PopupView(s, s.OpenPopup());
        p.Get("alpha").Select();
        p.WaitSelected("alpha");

        AppSession.Press(VirtualKeyShort.F2);
        Thread.Sleep(300);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        AppSession.Type("renamed");
        AppSession.Press(VirtualKeyShort.ENTER);
        p.WaitSelected("renamed");

        AppSession.Press(VirtualKeyShort.F2);
        Thread.Sleep(300);
        AppSession.Type("xyz");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);
        Assert.Equal("renamed", p.SelectedName());
        Assert.NotNull(s.FindPopup());
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-13 / MENU-08 / POP-14: 削除 → 次の項目を選択 → Ctrl+Z で戻る。新規フォルダ。中身のあるフォルダは 2 回確認。</summary>
    [UiFact]
    public void Delete_Undo_NewFolder()
    {
        using var s = new AppSession(TestData.Items(Items));
        var p = new PopupView(s, s.OpenPopup());
        p.Get("beta").Select();
        p.WaitSelected("beta");

        AppSession.Press(VirtualKeyShort.DELETE);
        var (box, text) = s.WaitMessageBox();
        Assert.Contains("「beta」を削除しますか?", text);
        AppSession.ClickButton(box, "はい");
        p.WaitSelected("gamma");
        Assert.Equal(["History", "alpha", "gamma"], p.RootTitles());

        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_Z);
        p.WaitSelected("beta");
        Assert.Equal(["History", "alpha", "beta", "gamma"], p.RootTitles());

        // 新規フォルダ: 選択項目の直後にでき、名前の変更欄が開く (MENU-08)
        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "新規フォルダを作る");
        p.WaitSelected("新しいフォルダ");
        Thread.Sleep(300);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        AppSession.Type("folder1");
        AppSession.Press(VirtualKeyShort.ENTER);
        p.WaitSelected("folder1");
        Assert.Equal(["History", "alpha", "beta", "folder1", "gamma"], p.RootTitles());

        // メニューの「名前の変更」でも、そのまま入力できる (POP-12)
        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "名前の変更");
        Thread.Sleep(500);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        AppSession.Type("folder2");
        AppSession.Press(VirtualKeyShort.ENTER);
        p.WaitSelected("folder2");

        // 中身のあるフォルダ (History に 1 件入れる) の削除は 2 回確認 → Ctrl+Z で中身ごと戻る (POP-14)
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.True(AppSession.WaitHidden(p.Window));
        using (var target = new TargetWindow())
        {
            target.SetClipboard("in history");
            Thread.Sleep(500);
        }
        p = new PopupView(s, s.OpenPopup());
        p.Get("History").Select();
        p.WaitSelected("History");
        AppSession.Press(VirtualKeyShort.DELETE);
        (box, _) = s.WaitMessageBox();
        AppSession.ClickButton(box, "はい");
        Assert.True(AppSession.WaitHidden(box));
        (box, text) = s.WaitMessageBox();
        Assert.Contains("フォルダの中身もすべて削除されます", text);
        AppSession.ClickButton(box, "はい");
        Assert.True(Retry.WhileFalse(() => p.Find("History") is null, TimeSpan.FromSeconds(3)).Result);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_Z);
        p.WaitSelected("History");
        Assert.Equal(["in history"], p.ChildTitles("History"));
        s.AssertNoErrorInLog();
    }

    /// <summary>MENU-12 / SET-01: メニューから設定画面を開いてキャンセルすると、ポップアップに戻る。</summary>
    [UiFact]
    public void Settings_FromMenu_ReturnsToPopup()
    {
        using var s = new AppSession(TestData.Items(Items));
        var p = new PopupView(s, s.OpenPopup());
        p.Get("alpha").Select();
        p.WaitSelected("alpha");

        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "設定");
        var dlg = s.WaitWindow("Charu4 の設定");
        var pages = dlg.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem)).Select(e => e.Name).ToArray();
        Assert.Equal(["一般", "ポップアップ", "ストックモード", "ビジュアル", "キー設定", "翻訳"], pages);
        AppSession.ClickButton(dlg, "キャンセル");
        Assert.True(AppSession.WaitHidden(dlg));
        Assert.NotNull(s.FindPopup());
        p.WaitFocus("alpha");

        // プロパティ (編集ダイアログ) も同様
        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "プロパティ");
        dlg = s.WaitWindow("プロパティ");
        Assert.Equal("alpha text", dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text);
        AppSession.ClickButton(dlg, "キャンセル");
        Assert.True(AppSession.WaitHidden(dlg));
        Assert.NotNull(s.FindPopup());
        p.WaitFocus("alpha");
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-06 / POP-18 / POP-19: Space で次へ (一周)、絞り込みの Esc、一致なし。</summary>
    [UiFact]
    public void Space_FilterEsc_NoMatch()
    {
        using var s = new AppSession(TestData.Items(Items));
        var p = new PopupView(s, s.OpenPopup());
        p.WaitSelected("History");

        AppSession.Press(VirtualKeyShort.SPACE);
        p.WaitSelected("alpha");
        AppSession.Press(VirtualKeyShort.SPACE);
        AppSession.Press(VirtualKeyShort.SPACE);
        p.WaitSelected("gamma");
        AppSession.Press(VirtualKeyShort.SPACE);
        p.WaitSelected("History");
        AppSession.Chord(VirtualKeyShort.SHIFT, VirtualKeyShort.SPACE);
        p.WaitSelected("gamma");

        // 絞り込み → Esc で解除 (選択は維持) → Esc で閉じる
        p.Filter("bet", "beta");
        Assert.Equal(["beta"], p.RootTitles());
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.True(Retry.WhileFalse(() => p.RootTitles().Length == 4, TimeSpan.FromSeconds(3)).Result);
        p.WaitSelected("beta");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.True(AppSession.WaitHidden(p.Window));

        // 一致なし
        p = new PopupView(s, s.OpenPopup());
        AppSession.Type("zzzzqqq");
        var empty = p.Window.FindFirstDescendant(cf => cf.ByAutomationId("FilterEmpty"));
        Assert.True(Retry.WhileFalse(() => empty is not null && !empty.IsOffscreen, TimeSpan.FromSeconds(3)).Result, "一致なしの表示が出ません");
        Assert.Empty(p.RootTitles());
        AppSession.Press(VirtualKeyShort.ENTER);
        Thread.Sleep(300);
        Assert.NotNull(s.FindPopup());
        s.AssertNoErrorInLog();
    }
}
