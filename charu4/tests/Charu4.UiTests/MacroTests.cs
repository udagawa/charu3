using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>マクロ・C# マクロ・プラグイン・セキュリティ (MANUAL-TEST.md の MAC / CS / PLG / SEC)。</summary>
[Collection(E2ECollection.Name)]
public class MacroTests
{
    /// <summary>何も貼られないことを確かめるときの待ち時間。</summary>
    private const int NothingMs = 1500;

    /// <summary>CS-01 / CS-02 / CS-03 / CS-04: C# マクロ (Sel・日付・Clip)。</summary>
    [UiFact]
    public void CSharp_Sel_Date_Clip()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("csupper", "<charuCS>return Sel.ToUpper();</charuCS>");
            b.Item("csdate", "<charuCS>DateTime.Now.ToString(\"yyyy-MM-dd\")</charuCS>");
            b.Item("cssum", "<charuCS>Clip.Split(\"\\r\\n\", StringSplitOptions.RemoveEmptyEntries).Sum(l => decimal.Parse(l)).ToString(\"N0\")</charuCS>");
        }));
        using var target = new TargetWindow();
        target.Text = "hello";
        target.Activate();
        target.Select(0, 5);
        s.Paste("csupper");
        s.AssertText(target, "HELLO", 15000);

        // 2 回目 (コンパイル済み)
        target.Text = "abc";
        target.Activate();
        target.Select(0, 3);
        s.Paste("csupper");
        s.AssertText(target, "ABC");

        target.Text = "";
        target.Activate();
        s.Paste("csdate");
        s.AssertText(target, DateTime.Now.ToString("yyyy-MM-dd"), 10000);

        target.Text = "";
        target.SetClipboard("1000\r\n2000\r\n3000");
        target.Activate();
        s.Paste("cssum");
        s.AssertText(target, "6,000", 10000);
        s.AssertNoErrorInLog();
    }

    /// <summary>CS-05 / CS-06 / CS-07: コンパイルエラー・実行時エラー・タイムアウトは通知して何も貼らない (クリップボードは元のまま)。</summary>
    [UiFact]
    public void CSharp_Errors_NothingPasted()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("cserr", "<charuCS>return Sel.ToUpperX();</charuCS>");
            b.Item("csexc", "<charuCS>throw new Exception(\"テストエラー\");</charuCS>");
            b.Item("csslow", "<charuCS>System.Threading.Thread.Sleep(8000); return \"late\";</charuCS>");
        }));
        using var target = new TargetWindow();
        target.SetClipboard("元の内容");
        target.Activate();

        s.Paste("cserr");
        s.WaitLog("[WARN] C# マクロのコンパイルエラー", 15000);
        target.Activate();
        s.Paste("csexc");
        s.WaitLog("[WARN] C# マクロの実行中にエラーが発生しました。", 10000);
        target.Activate();
        s.Paste("csslow");
        s.WaitLog("[WARN] C# マクロがタイムアウトしました (5 秒)", 10000);
        Thread.Sleep(NothingMs);
        Assert.Equal("", target.Text);
        Assert.Equal("元の内容", target.GetClipboard());
        s.AssertNoErrorInLog();
    }

    /// <summary>CS-08 / CS-09: timeout 指定で 5 秒を超えても完了する。実行中の Esc で中止。</summary>
    [UiFact]
    public void CSharp_TimeoutOption_AndEscCancel()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("cslong", "<charuCS>// charu4: timeout=30\r\nSystem.Threading.Thread.Sleep(6500);\r\nreturn \"完了\";</charuCS>");
        }));
        using var target = new TargetWindow();
        target.Activate();
        s.Paste("cslong");
        s.AssertText(target, "完了", 15000);

        target.Text = "";
        target.Activate();
        s.Paste("cslong");
        Thread.Sleep(1500);
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.WaitLog("[WARN] マクロの実行を中止しました。", 5000);
        Thread.Sleep(6000);
        Assert.Equal("", target.Text);
        s.AssertNoErrorInLog();
    }

    /// <summary>MAC-11 / MAC-12 / MAC-13 / MAC-14 / MAC-16 / MAC-17: 拡張マクロ・旧形式タグ。</summary>
    [UiFact]
    public void ExtendedMacros()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("befor", "置き換え", "BeforKey=ctrl,a\r\nAfterKey=enter");
            b.Folder("inherit", "AfterKey=enter", f => f.Item("child", "子"));
            b.Item("nomacro", "<charuMACRO>$Y/$M/$D</charuMACRO>", "Macro=no");
            b.Item("nokey", "a<charuMACRO_KEY>enter</charuMACRO_KEY>b", "Macro=no");
            b.Folder("mover", "Move=yes", f =>
            {
                f.Item("m1", "1");
                f.Item("m2", "2");
                f.Item("m3", "3");
            });
            b.Item("oldtag", "<charu2MACRO>$Y</charu2MACRO>");
            b.Item("shifthome", "abc<charuMACRO_KEY>shift,home</charuMACRO_KEY>");
        }));
        using var target = new TargetWindow();

        // BeforKey=ctrl,a (全選択) → 置き換え → AfterKey=enter (MAC-12)
        target.Text = "old text";
        target.Activate();
        s.Paste("befor");
        s.AssertText(target, "置き換え\r\n");

        // フォルダの AfterKey を継承 (MAC-13)
        target.Text = "";
        target.Activate();
        s.Paste("child");
        s.AssertText(target, "子\r\n");

        // Macro=no: タグごとそのまま (MAC-14)
        target.Text = "";
        target.Activate();
        s.Paste("nomacro");
        s.AssertText(target, "<charuMACRO>$Y/$M/$D</charuMACRO>");
        target.Text = "";
        target.Activate();
        s.Paste("nokey");
        s.AssertText(target, "a<charuMACRO_KEY>enter</charuMACRO_KEY>b");

        // 旧形式タグ (MAC-17)
        target.Text = "";
        target.Activate();
        s.Paste("oldtag");
        s.AssertText(target, DateTime.Now.Year.ToString());

        // 修飾キー付きのキーマクロ: abc を入れてから行頭まで選択 (MAC-11)
        target.Text = "xy";
        target.Activate();
        s.Paste("shifthome");
        s.AssertText(target, "xyabc");
        Assert.True(Retry.WhileFalse(() => target.Invoke(() => target.SelectedText) == "xyabc", TimeSpan.FromSeconds(3)).Result,
            $"行頭まで選択されていません: '{target.Invoke(() => target.SelectedText)}'");

        // Move=yes: 貼り付けた項目がフォルダの先頭へ (MAC-16)
        target.Text = "";
        target.Activate();
        s.Paste("m3");
        target.WaitText(t => t == "3");
        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["m3", "m1", "m2"], p.ChildTitles("mover"));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>SEC-06 / SEC-07: 選択文字列・クリップボードの中のタグは実行しない。</summary>
    [UiFact]
    public void TagsInSelectionAndClipboard_AreNotExecuted()
    {
        const string evil = "<charuCS>return \"X\";</charuCS>$SHELL<nosuch-evil.exe>$SHELL<charuMACRO_KEY>ctrl,a</charuMACRO_KEY>";
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("tsel", "<charuMACRO>「$SEL」</charuMACRO>");
            b.Item("tclip", "<charuMACRO>[$CLIP]</charuMACRO>");
        }));
        using var target = new TargetWindow();
        target.Text = evil;
        target.Activate();
        target.Select(0, evil.Length);
        s.Paste("tsel");
        s.AssertText(target, "「" + evil + "」");

        target.Text = "";
        target.SetClipboard(evil);
        target.Activate();
        s.Paste("tclip");
        s.AssertText(target, "[" + evil + "]");
        Assert.DoesNotContain("実行できませんでした", s.ReadLog());
        s.AssertNoErrorInLog();
    }

    /// <summary>PLG-03 / PLG-04 / PLG-05 / PLG-12: 組み込みのプラグイン (repDic・convText・URLencode)。</summary>
    [UiFact]
    public void BuiltinPlugins()
    {
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("repdic", "<charuMACRO>$PLUG-IN<repDic,rep.dic,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("conv142", "<charuMACRO>$PLUG-IN<convText,142,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("conv151", "<charuMACRO>$PLUG-IN<convText,151,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("conv416", "<charuMACRO>$PLUG-IN<convText,416,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("conv311", "<charuMACRO>$PLUG-IN<convText,311,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("urlutf", "<charuMACRO>$PLUG-IN<URLencode,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("urlsjis", "<charuMACRO>$PLUG-IN<URLencode,charset=shift_jis,$SEL>$PLUG-IN</charuMACRO>");
        }));
        using var target = new TargetWindow();
        foreach (var (item, input, expected) in new[]
        {
            ("repdic", "１２３", "123"),
            ("conv142", "abc", "ABC"),
            ("conv151", "abc", "ａｂｃ"),
            ("conv416", "abc", "YWJj"),
            ("urlutf", "あ", "%e3%81%82"),
            ("urlsjis", "あ", "%82%a0"),
        })
        {
            target.Text = input;
            target.Activate();
            target.Select(0, input.Length);
            s.Paste(item);
            Assert.True(Retry.WhileFalse(() => target.Text == expected, TimeSpan.FromSeconds(5)).Result,
                $"{item}: 「{input}」→「{target.Text}」(期待「{expected}」)\n{s.ReadLog()}\n--- 貼り付け先\n{target.Events}");
        }

        // 廃止タイプは通知する (PLG-05)。結果が空のときは貼り付けないので、選択範囲はそのまま残る (仕様書は「空に置き換わる」)
        target.Text = "abc";
        target.Activate();
        target.Select(0, 3);
        s.Paste("conv311");
        s.WaitLog("[WARN] convText: 変換タイプ 311 は廃止しました。");
        Thread.Sleep(NothingMs);
        Assert.Equal("abc", target.Text);
        s.AssertNoErrorInLog();
    }

    /// <summary>PLG-06 / PLG-07 / PLG-09 / SEC-01 / SEC-02: C# プラグイン (plugins\ の .csx だけ実行する)。</summary>
    [UiFact]
    public void CSharpPlugins()
    {
        var evilDir = Path.Combine(Path.GetTempPath(), "charu4-uitest-evil");
        Directory.CreateDirectory(evilDir);
        var evil = Path.Combine(evilDir, "evil.csx");
        File.WriteAllText(evil, "\"EVIL\"");
        using var s = new AppSession(TestData.Build(b =>
        {
            b.Item("count", "<charuMACRO>$PLUG-IN<countText,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("countold", "<charuMACRO>$PLUG-IN<.\\plugin\\countText.dll,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("nosuch", "<charuMACRO>$PLUG-IN<nosuchplugin,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("surround", "<charuMACRO>$PLUG-IN<surround,【,】,$SEL>$PLUG-IN</charuMACRO>");
            b.Item("surroundbad", "<charuMACRO>$PLUG-IN<surround,abc>$PLUG-IN</charuMACRO>");
            b.Item("evilpath", $"<charuMACRO>$PLUG-IN<{evil},x>$PLUG-IN</charuMACRO>");
            b.Item("dicpath", "<charuMACRO>$PLUG-IN<repDic,C:\\Windows\\win.ini,abc>$PLUG-IN</charuMACRO>");
        }), plugins: ["countText.csx", "surround.csx"]);
        using var target = new TargetWindow();
        foreach (var item in new[] { "count", "countold" })
        {
            target.Text = "hello";
            target.Activate();
            target.Select(0, 5);
            s.Paste(item);
            Assert.True(Retry.WhileFalse(() => target.Text == "5", TimeSpan.FromSeconds(15)).Result, $"{item}: {target.Text}");
        }

        target.Text = "abc";
        target.Activate();
        target.Select(0, 3);
        s.Paste("surround");
        s.AssertText(target, "【abc】", 15000);

        target.Text = "";
        target.Activate();
        s.Paste("surroundbad");
        s.WaitLog("[WARN] C# マクロの実行中にエラーが発生しました。", 15000);

        target.Activate();
        s.Paste("nosuch");
        s.WaitLog("[WARN] プラグイン「nosuchplugin」が見つかりません。");

        target.Activate();
        s.Paste("evilpath");
        s.WaitLog($"[WARN] プラグイン「{evil}」が見つかりません。");

        target.Activate();
        s.Paste("dicpath");
        s.WaitLog("[WARN] repDic: 辞書ファイルが見つかりません");
        Thread.Sleep(NothingMs);
        Assert.DoesNotContain("EVIL", target.Text);
        Assert.DoesNotContain("abc", target.Text);
        s.AssertNoErrorInLog();
    }

    /// <summary>PLG-01 / PLG-02: input プラグイン (入力ダイアログ → 元のウィンドウに貼り付け)。</summary>
    [UiFact]
    public void InputPlugin()
    {
        using var s = new AppSession(TestData.Build(b => b.Item("input", "<charuMACRO>> $PLUG-IN<input,宛名>$PLUG-IN 様</charuMACRO>")));
        using var target = new TargetWindow();
        target.Activate();
        s.Paste("input");
        var dlg = s.WaitWindow("宛名", 10000);
        dlg.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit))!.AsTextBox().Text = "山田";
        AppSession.ClickButton(dlg, "OK");
        s.AssertText(target, "> 山田 様");

        // キャンセルは空で貼る
        target.Text = "";
        target.Activate();
        s.Paste("input");
        dlg = s.WaitWindow("宛名", 10000);
        AppSession.ClickButton(dlg, "キャンセル");
        s.AssertText(target, ">  様");
        s.AssertNoErrorInLog();
    }
}
