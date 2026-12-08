using Charu4.Core.Data;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>メニューの細部・D&amp;D・複数選択・表示位置・編集ダイアログ (MANUAL-TEST.md の MENU / POP / POS / EDIT)。</summary>
[Collection(E2ECollection.Name)]
public class MenuTests
{
    private static Action<DataTree> Seed => TestData.Build(b =>
    {
        b.HistoryFolder("Count=20");
        b.Item("alpha", "alpha text");
        b.Folder("fa", "", f =>
        {
            f.Item("a1", "a1 text");
            f.Folder("fsub", "", g => g.Item("s1", "s1 text"));
        });
        b.Folder("fempty", "", f => { });
        b.Folder("fb", "", f => f.Item("b1", "b1 text"));
        b.Item("omega", "omega text");
    });

    private static AutomationElement OpenMenu(AppSession s, PopupView p, string title)
    {
        p.Get(title).Select();
        p.WaitSelected(title);
        AppSession.PressApps();
        return s.WaitContextMenu();
    }

    private static bool IsEnabled(AutomationElement menu, string prefix)
    {
        return menu.FindAllDescendants(cf => cf.ByControlType(ControlType.MenuItem))
            .First(e => e.Name.StartsWith(prefix, StringComparison.Ordinal)).IsEnabled;
    }

    private static void InvokeSub(AutomationElement menu, string parent, string child)
    {
        var p = menu.FindAllChildren(cf => cf.ByControlType(ControlType.MenuItem)).First(e => e.Name.StartsWith(parent, StringComparison.Ordinal)).AsMenuItem();
        p.Expand();
        var c = Retry.WhileNull(() => p.FindAllDescendants(cf => cf.ByControlType(ControlType.MenuItem))
            .FirstOrDefault(e => e.Name.StartsWith(child, StringComparison.Ordinal)), TimeSpan.FromSeconds(3)).Result;
        Assert.True(c is not null, $"「{parent}」→「{child}」がありません");
        c!.AsMenuItem().Invoke();
    }

    /// <summary>MENU-02 / MENU-04 / MENU-09 / MENU-10 / MENU-11: 有効・無効、ロック/ワンタイム、データのコピーと貼り付け、フォルダのクリア。</summary>
    [UiFact]
    public void MenuCommands()
    {
        using var s = new AppSession(Seed);
        using (var t = new TargetWindow())
        {
            t.SetClipboard("once"); // Lock なしの履歴 → ワンタイム項目
            Thread.Sleep(400);
        }
        var p = new PopupView(s, s.OpenPopup());

        // ロック項目: ロックする は無効、ワンタイム項目にする は有効、フォルダの内容をクリアは無効、データを貼り付けは無効
        var menu = OpenMenu(s, p, "alpha");
        Assert.False(IsEnabled(menu, "フォルダの内容をクリア"));
        Assert.False(IsEnabled(menu, "データを貼り付け"));
        var sub = menu.FindAllChildren(cf => cf.ByControlType(ControlType.MenuItem)).First(e => e.Name.StartsWith("項目処理")).AsMenuItem();
        sub.Expand();
        Thread.Sleep(300);
        Assert.False(IsEnabled(sub, "ロックする"));
        Assert.True(IsEnabled(sub, "ワンタイム項目にする"));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);

        // ワンタイム項目: 逆 (MENU-02)。ロックすると「ロックする」が無効に変わる (MENU-04)
        menu = OpenMenu(s, p, "once");
        InvokeSub(menu, "項目処理", "ロックする");
        Thread.Sleep(300);
        menu = OpenMenu(s, p, "once");
        sub = menu.FindAllChildren(cf => cf.ByControlType(ControlType.MenuItem)).First(e => e.Name.StartsWith("項目処理")).AsMenuItem();
        sub.Expand();
        Thread.Sleep(300);
        Assert.False(IsEnabled(sub, "ロックする"));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);

        // フォルダのコピー → 別の項目で貼り付け: 直後に「<名前> のコピー」が中身ごと (MENU-09)
        menu = OpenMenu(s, p, "fb");
        Assert.True(IsEnabled(menu, "フォルダの内容をクリア"));
        AppSession.InvokeMenuItem(menu, "データをコピー");
        Thread.Sleep(300);
        menu = OpenMenu(s, p, "omega");
        AppSession.InvokeMenuItem(menu, "データを貼り付け");
        p.WaitSelected("fb のコピー");
        Assert.Equal([TestData.History, "alpha", "fa", "fempty", "fb", "omega", "fb のコピー"], p.RootTitles());
        Assert.Equal(["b1"], p.ChildTitles("fb のコピー"));

        // 自分の中にはコピーできない (MENU-10)
        menu = OpenMenu(s, p, "fa");
        AppSession.InvokeMenuItem(menu, "データをコピー");
        Thread.Sleep(300);
        menu = OpenMenu(s, p, "a1");
        AppSession.InvokeMenuItem(menu, "データを貼り付け");
        var (box, text) = s.WaitMessageBox();
        Assert.Contains("フォルダを自分自身の中にはコピーできません。", text);
        AppSession.ClickButton(box, "OK");
        Assert.True(s.WaitMessageBoxClosed());

        // フォルダの内容をクリア → 削除を元に戻す (MENU-11)
        menu = OpenMenu(s, p, "fa");
        AppSession.InvokeMenuItem(menu, "フォルダの内容をクリア");
        (box, _) = s.WaitMessageBox();
        AppSession.ClickButton(box, "はい");
        Assert.True(s.WaitMessageBoxClosed());
        Assert.True(Retry.WhileFalse(() => p.ChildTitles("fa").Length == 0, TimeSpan.FromSeconds(3)).Result);
        menu = OpenMenu(s, p, "fa");
        AppSession.InvokeMenuItem(menu, "削除を元に戻す");
        Assert.True(Retry.WhileFalse(() => p.ChildTitles("fa").Length == 2, TimeSpan.FromSeconds(3)).Result);
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-09 / POP-10 / POP-11: Shift+↑↓ (中身のあるフォルダへ)・Shift+← (最上位のフォルダへ)・F1 (内容表示)。</summary>
    [UiFact]
    public void ShiftNavigation_AndInfo()
    {
        using var s = new AppSession(Seed);
        var p = new PopupView(s, s.OpenPopup());
        p.Get("alpha").Select();
        p.WaitSelected("alpha");
        AppSession.ShiftArrow(VirtualKeyShort.DOWN);
        p.WaitSelected("fa");
        AppSession.ShiftArrow(VirtualKeyShort.DOWN);
        p.WaitSelected("fsub");
        AppSession.ShiftArrow(VirtualKeyShort.DOWN);
        p.WaitSelected("fb"); // 空の fempty は飛ばす
        AppSession.ShiftArrow(VirtualKeyShort.UP);
        p.WaitSelected("fsub");

        p.Get("s1").Select();
        p.WaitSelected("s1");
        AppSession.ShiftArrow(VirtualKeyShort.LEFT);
        p.WaitSelected("fa");

        // F1: タイトルと本文。Esc で閉じてもポップアップは残る
        p.Get("alpha").Select();
        p.WaitSelected("alpha");
        AppSession.Press(VirtualKeyShort.F1);
        var info = Retry.WhileNull(() => s.FindInApp(cf => cf.ByControlType(ControlType.Edit)), TimeSpan.FromSeconds(3)).Result;
        Assert.NotNull(info);
        var text = info!.AsTextBox().Text;
        Assert.Contains("alpha", text);
        Assert.Contains("alpha text", text);
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);
        Assert.NotNull(s.FindPopup());
        p.WaitFocus("alpha");
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-21 / POP-22 / POP-23 / MENU-06: Ctrl+Space・フォルダのチェック・ワンタイムは貼り付け後に消える・メニューの複数ペースト。</summary>
    [UiFact]
    public void MultiPaste_Variants()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("x1", "X1");
            b.Item("x2", "X2");
            b.Item("x3", "X3");
            b.Folder("fx", "", f =>
            {
                f.Item("y1", "Y1");
                f.Item("y2", "Y2");
            });
            b.HistoryFolder("Count=20", h => { });
        }));
        using var target = new TargetWindow();

        // Ctrl+Space を 2 回 (POP-21)
        target.Activate();
        var p = new PopupView(s, s.OpenPopup());
        p.WaitSelected("x1");
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.SPACE);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.SPACE);
        AppSession.Press(VirtualKeyShort.ENTER);
        s.AssertText(target, "X1X2");

        // フォルダにチェック → 中身すべて (POP-22)
        target.Text = "";
        target.Activate();
        p = new PopupView(s, s.OpenPopup());
        p.Get("fx").Select();
        p.WaitSelected("fx");
        AppSession.Press(VirtualKeyShort.TAB);
        AppSession.Press(VirtualKeyShort.ENTER);
        s.AssertText(target, "Y1Y2");

        // ワンタイム (Lock なしの履歴) 2 つにチェックして貼り付けると消える (POP-23)。メニューの複数ペースト (MENU-06)
        s.WaitIdle();
        target.SetClipboard("o1");
        Thread.Sleep(400);
        target.SetClipboard("o2");
        Thread.Sleep(400);
        target.Text = "";
        target.Activate();
        p = new PopupView(s, s.OpenPopup());
        var menu = OpenMenu(s, p, "o2");
        AppSession.InvokeMenuItem(menu, "複数ペースト");
        Thread.Sleep(300);
        p.Get("o1").Select();
        p.WaitSelected("o1");
        AppSession.Press(VirtualKeyShort.TAB);
        AppSession.Press(VirtualKeyShort.ENTER);
        s.AssertText(target, "o2o1");
        s.WaitIdle();
        p = new PopupView(s, s.OpenPopup());
        Assert.Empty(p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>MENU-13 / MENU-14 / MENU-15: ドラッグ &amp; ドロップで並べ替え・フォルダへ移動・不正な移動・絞り込み中は不可。</summary>
    [UiFact]
    public void DragAndDrop()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("d1", "1");
            b.Item("d2", "2");
            b.Item("d3", "3");
            b.Folder("dfolder", "", f => f.Folder("dsub", "", g => g.Item("ds1", "s")));
        }));
        var p = new PopupView(s, s.OpenPopup());

        // d3 を d1 の上半分へ → d1 の前に入る
        Drag(p.Get("d3"), p.Get("d1"), 0.25);
        Assert.True(Retry.WhileFalse(() => p.RootTitles().SequenceEqual(["d3", "d1", "d2", "dfolder"]), TimeSpan.FromSeconds(3)).Result,
            "並べ替えできません: " + string.Join(", ", p.RootTitles()));

        // d2 をフォルダの中央へ → フォルダの中に入る
        Drag(p.Get("d2"), p.Get("dfolder"), 0.5, header: true);
        Assert.True(Retry.WhileFalse(() => p.ChildTitles("dfolder").Contains("d2"), TimeSpan.FromSeconds(3)).Result,
            "フォルダに移動できません: " + string.Join(", ", p.ChildTitles("dfolder")));

        // フォルダを自分のサブフォルダへ → 移動しない (MENU-14)
        Drag(p.Get("dfolder"), p.Get("dsub"), 0.5, header: true);
        Thread.Sleep(500);
        Assert.Contains("dfolder", p.RootTitles());
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        // 再表示・再起動後も保持 (MENU-13)
        s.Restart();
        p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["d3", "d1", "dfolder"], p.RootTitles());
        Assert.Contains("d2", p.ChildTitles("dfolder"));

        // 絞り込み中はドラッグできない (MENU-15)
        p.Filter("d1", "d1");
        var before = p.RootTitles();
        Drag(p.Get("d1"), p.Get(before.Last()), 0.75);
        Thread.Sleep(500);
        Assert.Equal(before, p.RootTitles());
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>項目の見出し行 (TreeViewItem は子を含む大きさなので、テキストの行) の上の割合 ratio の位置にドロップする。</summary>
    private static void Drag(AutomationElement from, AutomationElement to, double ratio, bool header = false)
    {
        var src = HeaderRect(from);
        var dst = HeaderRect(to);
        var start = new System.Drawing.Point(src.Left + 40, src.Top + src.Height / 2);
        var end = new System.Drawing.Point(dst.Left + 40, dst.Top + (int)(dst.Height * ratio));
        Mouse.MoveTo(start);
        Mouse.Down(MouseButton.Left);
        // WPF のドラッグ開始のしきい値を超えるよう少しずつ動かす
        for (int i = 1; i <= 10; i++)
        {
            Mouse.MoveTo(new System.Drawing.Point(start.X + (end.X - start.X) * i / 10, start.Y + (end.Y - start.Y) * i / 10));
            Thread.Sleep(30);
        }
        Thread.Sleep(200);
        Mouse.Up(MouseButton.Left);
        Wait.UntilInputIsProcessed();
        Thread.Sleep(300);
    }

    private static System.Drawing.Rectangle HeaderRect(AutomationElement item)
    {
        // 見出し (タイトルの Text) の行。行の高さは 24px 程度
        var text = item.FindAllChildren(cf => cf.ByControlType(ControlType.Text)).Last();
        var r = text.BoundingRectangle;
        var row = item.BoundingRectangle;
        return new System.Drawing.Rectangle(row.Left, r.Top - 3, row.Width, Math.Max(r.Height + 6, 20));
    }

    /// <summary>POS-02 / POS-03: 出現位置 (マウスカーソル位置・画面中央・画面右下)。</summary>
    [UiFact]
    public void PopupPositions()
    {
        foreach (var (pos, check) in new (int, Func<System.Drawing.Rectangle, System.Drawing.Rectangle, bool>)[]
        {
            (1, (r, wa) => Math.Abs(r.Left - 300) <= 2 && Math.Abs(r.Top - 300) <= 2),
            (4, (r, wa) => Math.Abs(r.Left + r.Width / 2 - (wa.Left + wa.Width / 2)) <= 2 && Math.Abs(r.Top + r.Height / 2 - (wa.Top + wa.Height / 2)) <= 2),
            (6, (r, wa) => Math.Abs(r.Right - wa.Right) <= 2 && Math.Abs(r.Bottom - wa.Bottom) <= 2),
            (2, (r, wa) => Math.Abs(r.Left - wa.Left) <= 2 && Math.Abs(r.Top - wa.Top) <= 2),
        })
        {
            using var s = new AppSession(TestData.Items(("alpha", "a")), $"[Popup]\r\nPosition={pos}");
            Mouse.MoveTo(new System.Drawing.Point(300, 300));
            var popup = s.OpenPopup();
            var r = popup.BoundingRectangle;
            var wa = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(300, 300)).WorkingArea;
            Assert.True(check(r, wa), $"Position={pos}: ポップアップ {r} / 作業領域 {wa}");
            AppSession.Press(VirtualKeyShort.ESCAPE);
            s.AssertNoErrorInLog();
        }
    }

    /// <summary>EDIT-03 / EDIT-04 / EDIT-13 / EDIT-16: プロパティで編集・キャンセル・フォルダのプロパティ・ワンタイムで追加。</summary>
    [UiFact]
    public void EditDialog()
    {
        using var s = new AppSession(Seed);
        using var target = new TargetWindow();
        var p = new PopupView(s, s.OpenPopup());

        // 編集して OK: 内容が変わり、作成・更新・ID が出る (EDIT-03)
        AppSession.InvokeMenuItem(OpenMenu(s, p, "alpha"), "プロパティ");
        var dlg = s.WaitWindow("プロパティ");
        Assert.Contains("ID", dlg.FindFirstDescendant(cf => cf.ByAutomationId("InfoText"))!.Name);
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text = "changed";
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("OkButton"))!.AsButton().Invoke();
        Assert.True(AppSession.WaitHidden(dlg));

        // キャンセル / Esc では変わらない (EDIT-04)
        AppSession.InvokeMenuItem(OpenMenu(s, p, "alpha"), "プロパティ");
        dlg = s.WaitWindow("プロパティ");
        Assert.Equal("changed", dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text);
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text = "not saved";
        AppSession.ClickButton(dlg, "キャンセル");
        Assert.True(AppSession.WaitHidden(dlg));
        AppSession.InvokeMenuItem(OpenMenu(s, p, "alpha"), "プロパティ");
        dlg = s.WaitWindow("プロパティ");
        Assert.Equal("changed", dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text);
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text = "not saved";
        dlg.Focus();
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.True(AppSession.WaitHidden(dlg));

        // フォルダのプロパティ: テキスト欄は無効。履歴フォルダにできる (EDIT-13)
        AppSession.InvokeMenuItem(OpenMenu(s, p, "fb"), "プロパティ");
        dlg = s.WaitWindow("フォルダのプロパティ");
        Assert.False(dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.IsEnabled);
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("HistoryCheck"))!.AsCheckBox().IsChecked = true;
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("OkButton"))!.AsButton().Invoke();
        Assert.True(AppSession.WaitHidden(dlg));

        // 種類「ワンタイム項目」で追加 → 貼り付けると消える (EDIT-16)
        AppSession.InvokeMenuItem(OpenMenu(s, p, "omega"), "データを追加");
        dlg = s.WaitWindow("データの追加");
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox().Text = "onetime add";
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("KindCombo"))!.AsComboBox().Select(1);
        dlg.FindFirstDescendant(cf => cf.ByAutomationId("OkButton"))!.AsButton().Invoke();
        Assert.True(AppSession.WaitHidden(dlg));
        p.WaitSelected("onetime add");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        // fb は履歴フォルダになったので、コピーが入る (EDIT-13)。alpha は変更後の本文で貼られる
        target.SetClipboard("into fb");
        Thread.Sleep(400);
        target.Activate();
        s.Paste("alpha");
        s.AssertText(target, "changed");
        target.Text = "";
        target.Activate();
        s.Paste("onetime add");
        s.AssertText(target, "onetime add");
        s.WaitIdle();
        p = new PopupView(s, s.OpenPopup());
        Assert.Null(p.Find("onetime add"));
        Assert.Contains("into fb", p.ChildTitles("fb"));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }
}
