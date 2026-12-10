using Charu4.Core.Data;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>起動・保存・履歴・ストックモード・項目のホットキー (MANUAL-TEST.md の ST / DAT / HIS / STK / HOT / ERR)。</summary>
[Collection(E2ECollection.Name)]
public class DataTests
{
    /// <summary>ST-02 / ST-05 / ERR-06: 初回起動で設定ファイルとデータができる。二重起動はメッセージを出して終わる。</summary>
    [UiFact]
    public void FirstRun_Files_AndSingleInstance()
    {
        using var s = new AppSession();
        var toml = File.ReadAllText(Path.Combine(s.Dir, "Charu4.toml"));
        foreach (var sec in new[] { "[general]", "[data]", "[popup]", "[stock]", "[visual]", "[keys]", "[[template.macro]]", "[[template.data_macro]]" })
        {
            Assert.Contains(sec, toml);
        }
        Assert.Contains("Start Charu4 ", s.ReadLog());

        // 二重起動 (ST-05)
        using var second = FlaUI.Core.Application.Launch(s.ExePath);
        var box = Retry.WhileNull(() => second.GetAllTopLevelWindows(s.Automation).FirstOrDefault(w => w.ClassName == "#32770"),
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100)).Result;
        Assert.NotNull(box);
        Assert.Contains("Charu4 は既に起動しています。",
            string.Join("\n", box!.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text)).Select(t => t.Name)));
        AppSession.ClickButton(box, "OK");
        Assert.True(Retry.WhileFalse(() => second.HasExited, TimeSpan.FromSeconds(5)).Result, "2 つ目のプロセスが終わりません");
        Assert.False(s.App.HasExited);

        // 空の設定ファイル (ERR-06): 既定値で起動し、全項目が書かれる
        File.WriteAllText(Path.Combine(s.Dir, "Charu4.toml"), "");
        s.Restart();
        toml = File.ReadAllText(Path.Combine(s.Dir, "Charu4.toml"));
        Assert.Contains("[[template.macro]]", toml);
        Assert.Contains("hotkey = \"Alt+X\"", toml);
        s.AssertNoErrorInLog();
    }

    /// <summary>DAT-01 / POP-07 / POP-08: 自動保存 (強制終了しても残る)・選択位置と開閉状態。</summary>
    [UiFact]
    public void AutoSave_AndRestoreState_AfterKill()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.HistoryFolder(children: h => { });
            b.Item("lock1", "l");
            b.Folder("fa", "", f => f.Item("a1", "a"), open: false);
            b.Folder("fb", "", f => f.Item("b1", "b"), open: true);
        }));
        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal([TestData.History, "lock1", "fa", "fb"], p.RootTitles());
        // fa を開き、fb を閉じ、a1 を選んで閉じる
        p.Get("fa").Select();
        p.WaitSelected("fa");
        AppSession.Press(VirtualKeyShort.RIGHT);
        p.Get("fb").Select();
        p.WaitSelected("fb");
        AppSession.Press(VirtualKeyShort.LEFT);
        p.Get("a1").Select();
        p.WaitSelected("a1");

        // F2 で名前を変えて閉じる (閉じたときに保存される) → 強制終了
        AppSession.Press(VirtualKeyShort.F2);
        Thread.Sleep(300);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        AppSession.Type("a1renamed");
        AppSession.Press(VirtualKeyShort.ENTER);
        p.WaitSelected("a1renamed");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.True(AppSession.WaitHidden(p.Window));
        Thread.Sleep(1000);

        s.Restart();
        p = new PopupView(s, s.OpenPopup());
        p.WaitSelected("a1renamed");
        Assert.Equal([TestData.History, "lock1", "fa", "fb"], p.RootTitles());
        Assert.Equal(FlaUI.Core.Definitions.ExpandCollapseState.Expanded, p.Get("fa").ExpandCollapseState);
        Assert.Equal(FlaUI.Core.Definitions.ExpandCollapseState.Collapsed, p.Get("fb").ExpandCollapseState);
        AppSession.Press(VirtualKeyShort.ESCAPE);

        // ポップアップを開かずに変更 (履歴への記録) → 約 3 秒後の自動保存を待って強制終了 (DAT-01)。
        // ポップアップを開いている間の変更は、閉じたときに保存される
        s.WaitIdle();
        using (var target = new TargetWindow())
        {
            target.SetClipboard("saved by timer");
        }
        Thread.Sleep(5000);
        s.Restart();
        p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["saved by timer"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>HIS-03 / HIS-04 / HIS-05 / HIS-06 / HIS-07: 件数制限・重複は先頭へ・ロックの引き継ぎ・Lock の有無と再起動。</summary>
    [UiFact]
    public void History_Options()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.HistoryFolder("Count=3\r\nLock=yes");
            b.Folder("nolock", "", f => { }, open: true);
        }));
        using var target = new TargetWindow();
        void Copy(string text)
        {
            target.SetClipboard(text);
            Thread.Sleep(400);
        }

        foreach (var t in new[] { "a1", "a2", "a3", "a4" })
        {
            Copy(t);
        }
        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["a4", "a3", "a2"], p.ChildTitles(TestData.History)); // HIS-03
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        Copy("a2");
        p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["a2", "a4", "a3"], p.ChildTitles(TestData.History)); // HIS-04
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        // 再起動しても残る (Lock=yes) (HIS-07)
        s.Restart();
        p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["a2", "a4", "a3"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>HIS-05 / HIS-07 / DAT-02: DuplicationMove=no と、Lock なし (ワンタイム) の履歴は再起動で消える。</summary>
    [UiFact]
    public void History_NoMove_NoLock()
    {
        using var s = new AppSession(TestData.Build(b => b.HistoryFolder("Count=20\r\nDuplicationMove=no")));
        using var target = new TargetWindow();
        foreach (var t in new[] { "c1", "c2", "c1" })
        {
            target.SetClipboard(t);
            Thread.Sleep(400);
        }
        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["c1", "c2", "c1"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        s.Restart();
        p = new PopupView(s, s.OpenPopup());
        Assert.Empty(p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>STK-01 / STK-02 / STK-04 / STK-11: ストックモードで溜めて、Ctrl+V で古い順に貼り付け、空になったら終わる。</summary>
    [UiFact]
    public void StockMode_Fifo()
    {
        using var s = new AppSession(TestData.Build(b => b.HistoryFolder()));
        using var target = new TargetWindow();
        target.Activate();
        AppSession.PressStockHotKey();
        s.WaitLog("StockMode=True");
        foreach (var t in new[] { "s1", "s1", "s2", "s3" })
        {
            target.SetClipboard(t);
            Thread.Sleep(400);
        }
        // 溜まった項目 (ルートの先頭にワンタイム) と履歴 (STK-01 / STK-04 / STK-11)
        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["s3", "s2", "s1", TestData.History], p.RootTitles());
        Assert.Equal(["s3", "s2", "s1"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        target.Activate();
        for (int i = 0; i < 3; i++)
        {
            AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
            Thread.Sleep(400);
        }
        s.AssertText(target, "s1s2s3");
        s.WaitLog("StockMode=False");
        s.AssertNoErrorInLog();
    }

    /// <summary>STK-03 / STK-06: ストック 0 件の貼り付けはクリップボードのまま・オフにしても溜めた項目は残る。</summary>
    [UiFact]
    public void StockMode_Empty_AndOff()
    {
        using var s = new AppSession(TestData.Build(b => b.HistoryFolder()));
        using var target = new TargetWindow();
        target.SetClipboard("zz");
        Thread.Sleep(300);
        target.Activate();
        AppSession.PressStockHotKey();
        s.WaitLog("StockMode=True");
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
        s.AssertText(target, "zz");
        s.WaitLog("StockMode=False");

        AppSession.PressStockHotKey();
        Assert.True(Retry.WhileFalse(() => s.ReadLog().Split("StockMode=True").Length == 3, TimeSpan.FromSeconds(3)).Result);
        target.SetClipboard("k1");
        Thread.Sleep(400);
        target.SetClipboard("k2");
        Thread.Sleep(400);
        AppSession.PressStockHotKey();
        Assert.True(Retry.WhileFalse(() => s.ReadLog().Split("StockMode=False").Length == 3, TimeSpan.FromSeconds(3)).Result);
        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["k2", "k1", TestData.History], p.RootTitles());
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        // オフなので Ctrl+V は普通の貼り付け
        target.Text = "";
        target.Activate();
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
        s.AssertText(target, "k2");
        s.AssertNoErrorInLog();
    }

    /// <summary>HOT-01 / HOT-02 / HOT-04 / HOT-05 / HOT-07: 項目・フォルダのホットキーとダイレクトコピー。</summary>
    [UiFact]
    public void ItemHotKeys_AndDirectCopy()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("hot", "<charuMACRO>$Y/$M/$D</charuMACRO>", "HotKey=ctrl+alt+shift+F21");
            b.Folder("hotfolder", "HotKey=ctrl+alt+shift+F20", f =>
            {
                f.Item("hf1", "1");
                f.Item("hf2", "2");
            }, open: false);
            b.Item("dc", "古い本文", "DirectCopyKey=ctrl+alt+shift+F19"); // gitleaks:allow (ホットキーの設定)
            b.Folder("dcfolder", "DirectCopyKey=ctrl+alt+shift+F18", f => { }, open: true); // gitleaks:allow
        }));
        using var target = new TargetWindow();
        target.Activate();
        Thread.Sleep(300);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F21);
        s.AssertText(target, TestData.Today); // HOT-01

        // フォルダのホットキー: そのフォルダを開いて先頭の項目を選んだポップアップ (HOT-02)
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F20);
        var popup = Retry.WhileNull(s.FindPopup, TimeSpan.FromSeconds(5)).Result;
        Assert.NotNull(popup);
        var p = new PopupView(s, popup!);
        p.WaitSelected("hf1");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();

        // ダイレクトコピー: 選択文字列で本文を置き換える。クリップボードはそのまま (HOT-05)
        target.SetClipboard("元の内容");
        target.Text = "新しい本文";
        target.Activate();
        target.Select(0, target.Text.Length);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F19);
        Thread.Sleep(1500);
        Assert.Equal("元の内容", target.GetClipboard());
        // フォルダのダイレクトコピー: 先頭にロック項目を追加 (HOT-07)
        target.Text = "追加1";
        target.Activate();
        target.Select(0, target.Text.Length);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F18);
        Thread.Sleep(1500);
        p = new PopupView(s, s.OpenPopup());
        p.Get("dc").Select();
        p.WaitSelected("dc");
        AppSession.Press(VirtualKeyShort.F1);
        Assert.True(Retry.WhileFalse(() => s.FindInApp(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit)) is { } e
            && e.AsTextBox().Text.Contains("新しい本文"), TimeSpan.FromSeconds(3)).Result, "ダイレクトコピーで本文が変わっていません");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.Equal(["追加1"], p.ChildTitles("dcfolder"));

        // 削除するとホットキーも外れ、元に戻すと再び使える (HOT-04)
        p.Get("hot").Select();
        p.WaitSelected("hot");
        AppSession.Press(VirtualKeyShort.DELETE);
        var (box, _) = s.WaitMessageBox();
        AppSession.ClickButton(box, "はい");
        Assert.True(s.WaitMessageBoxClosed());
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        target.Text = "";
        target.Activate();
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F21);
        Thread.Sleep(1500);
        Assert.Equal("", target.Text);
        p = new PopupView(s, s.OpenPopup());
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_Z);
        p.WaitSelected("hot");
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        target.Activate();
        Thread.Sleep(500);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F21);
        s.AssertText(target, TestData.Today);
        s.AssertNoErrorInLog();
    }

    /// <summary>ERR-04: データファイルが壊れていると、ダイアログを出して空で起動し、元のファイルを上書きしない。</summary>
    [UiFact]
    public void BrokenDataFile_IsNotOverwritten()
    {
        using var s = new AppSession();
        var data = Path.Combine(s.Dir, "Charu4.duckdb");
        s.App.Kill();
        Assert.True(Retry.WhileFalse(() => s.App.HasExited, TimeSpan.FromSeconds(5)).Result);
        Thread.Sleep(300);
        foreach (var f in Directory.GetFiles(s.Dir, "Charu4.duckdb*"))
        {
            File.Delete(f);
        }
        File.WriteAllText(data, "broken");
        s.Restart();
        var (box, text) = s.WaitMessageBox(10000);
        Assert.Contains("データファイルを読み込めませんでした。", text);
        AppSession.ClickButton(box, "OK");
        Assert.True(s.WaitMessageBoxClosed(), "ダイアログが閉じません");
        var p = new PopupView(s, s.OpenPopup());
        Assert.Empty(p.RootTitles());
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitIdle();
        Thread.Sleep(4000);
        Assert.Equal("broken", File.ReadAllText(data));
    }
}
