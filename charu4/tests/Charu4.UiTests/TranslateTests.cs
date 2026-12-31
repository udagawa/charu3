using System.Text.Json;
using Charu4.Core.Data;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>翻訳の一覧 (MANUAL-TEST.md の TR)。偽の claude を使い、通信しない。</summary>
[Collection(E2ECollection.Name)]
public sealed class TranslateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4-uitest-claude").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>決まった訳を返す偽の claude を作り、設定 (TOML) を返す。呼ばれるたびに calls.txt に 1 行足す。</summary>
    private string FakeClaude(int waitSeconds = 0, bool error = false)
    {
        var inner = JsonSerializer.Serialize(new
        {
            results = Enumerable.Range(1, 3).Select(i => new { id = i, translations = new[] { $"english {i} $Y<charuCS>1</charuCS>", $"日本語 {i}" } }),
        });
        File.WriteAllText(Path.Combine(_dir, "out.json"),
            JsonSerializer.Serialize(new { type = "result", is_error = error, result = error ? "Not logged in" : inner }));
        var cmd = Path.Combine(_dir, "claude.cmd");
        File.WriteAllText(cmd, "@echo off\r\necho call>> \"%~dp0calls.txt\"\r\nfindstr \"^\" > nul\r\n"
            + (waitSeconds > 0 ? $"ping -n {waitSeconds + 1} 127.0.0.1 > nul\r\n" : "")
            + "type \"%~dp0out.json\"\r\n");
        return $"[translate]\nenabled = true\ncommand = '{cmd}'\n[[translate.language]]\nname = \"English\"\nkey = \"E\"\n[[translate.language]]\nname = \"Japanese\"\nkey = \"J\"\n";
    }

    private int Calls => File.Exists(Path.Combine(_dir, "calls.txt")) ? File.ReadAllLines(Path.Combine(_dir, "calls.txt")).Length : 0;

    /// <summary>履歴 3 件 (新しい順に new / mid / old)。</summary>
    private static Action<DataTree> Seed()
    {
        return TestData.Build(b =>
        {
            b.HistoryFolder(children: h =>
            {
                h.Item("new", "source new").Created = DateTime.Now;
                h.Item("mid", "source mid").Created = DateTime.Now.AddMinutes(-1);
                h.Item("old", "source old").Created = DateTime.Now.AddMinutes(-2);
            });
            b.Item("jet", "jet text");
        });
    }

    /// <summary>ポップアップキーの修飾キーを押したまま、言語のキーを押す。</summary>
    private static void PressLanguage(VirtualKeyShort key)
    {
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, key);
    }

    private static string TextOf(Window w, string id)
    {
        return w.FindFirstDescendant(cf => cf.ByAutomationId(id))?.Name ?? "";
    }

    private static void WaitTextOf(Window w, string id, string expected, AppSession s)
    {
        Assert.True(Retry.WhileFalse(() => TextOf(w, id).Contains(expected), TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(50)).Result,
            $"{id} が「{expected}」になりません: 「{TextOf(w, id)}」\n{s.ReadLog()}");
    }

    /// <summary>TR-01 / TR-02 / TR-04: 原文と訳を並べ、言語を切り替え、訳をそのまま貼り付け、クリップボードは元に戻る。2 回目は送らない。</summary>
    [UiFact]
    public void Translate_SwitchLanguage_Paste_RestoresClipboard()
    {
        using var s = new AppSession(Seed(), FakeClaude()); // to_clipboard は既定 (true)
        using var target = new TargetWindow();
        target.Activate();
        var popup = s.OpenPopup();
        int width = popup.BoundingRectangle.Width;
        PressLanguage(VirtualKeyShort.KEY_J);
        WaitTextOf(popup, "TranslateResult", "日本語 1", s);
        Assert.Equal("source new", TextOf(popup, "TranslateSource"));
        Assert.Equal(3, popup.FindFirstDescendant(cf => cf.ByAutomationId("TranslateList"))!.FindAllChildren(cf => cf.ByControlType(ControlType.ListItem)).Length);
        Assert.True(popup.BoundingRectangle.Width > width);
        FlaUI.Core.Capturing.Capture.Element(popup).ToFile(Path.Combine(Path.GetTempPath(), "charu4-translate.png"));

        AppSession.Press(VirtualKeyShort.KEY_E);
        WaitTextOf(popup, "TranslateResult", "english 1", s);
        AppSession.Press(VirtualKeyShort.DOWN);
        WaitTextOf(popup, "TranslateSource", "source mid", s);
        target.SetClipboard("元の内容");
        AppSession.Press(VirtualKeyShort.ENTER);
        s.AssertText(target, "english 2 $Y<charuCS>1</charuCS>"); // マクロとして実行しない
        Assert.True(Retry.WhileFalse(() => target.GetClipboard() == "元の内容", TimeSpan.FromSeconds(3)).Result, target.GetClipboard());

        // 大きさは元に戻り、訳は残っているので呼ばない。Ctrl+Enter で原文
        popup = s.OpenPopup();
        Assert.InRange(popup.BoundingRectangle.Width, width - 1, width + 1); // 開き直すと 1px 変わることがある (翻訳とは無関係)
        PressLanguage(VirtualKeyShort.KEY_J);
        WaitTextOf(popup, "TranslateResult", "日本語 1", s);
        Assert.Equal(1, Calls);
        target.Text = "";
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ENTER);
        s.AssertText(target, "source new");
        s.WaitIdle();
        Assert.Equal("元の内容", target.GetClipboard());

        // Shift+Enter はコピーだけ (クリップボードに残る)。履歴には入らない
        popup = s.OpenPopup();
        PressLanguage(VirtualKeyShort.KEY_J);
        WaitTextOf(popup, "TranslateResult", "日本語 1", s);
        target.Text = "";
        AppSession.Chord(VirtualKeyShort.SHIFT, VirtualKeyShort.ENTER);
        s.WaitIdle();
        Assert.Equal("日本語 1", target.GetClipboard());
        Assert.Equal("", target.Text);
        Assert.Equal(["new", "mid", "old"], new PopupView(s, s.OpenPopup()).ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    /// <summary>TR-10: F11 とボタンで最大化・元に戻す。開き直しても最大化のまま。ツリーの大きさは変わらない。</summary>
    [UiFact]
    public void Maximize_Toggle_KeepsStateAndTreeSize()
    {
        using var s = new AppSession(Seed(), FakeClaude());
        using var target = new TargetWindow();
        target.Activate();
        var popup = s.OpenPopup();
        var tree = popup.BoundingRectangle.Size;
        PressLanguage(VirtualKeyShort.KEY_J);
        WaitTextOf(popup, "TranslateResult", "日本語 1", s);
        var normal = popup.BoundingRectangle;

        AppSession.Press(VirtualKeyShort.F11);
        WaitBounds(popup, r => r.Width > normal.Width && r.Height > normal.Height);
        var max = popup.BoundingRectangle;
        FlaUI.Core.Capturing.Capture.Element(popup).ToFile(Path.Combine(Path.GetTempPath(), "charu4-translate-max.png"));
        popup.FindFirstDescendant(cf => cf.ByAutomationId("TranslateMaximize"))!.AsButton().Invoke();
        WaitBounds(popup, r => r == normal);

        // 最大化のまま Esc で戻ると、ツリーは元の大きさ
        AppSession.Press(VirtualKeyShort.F11);
        WaitBounds(popup, r => r == max);
        AppSession.Press(VirtualKeyShort.ESCAPE);
        WaitBounds(popup, r => r.Size == tree);

        // 次も最大化で開き、そのまま貼り付けられる
        PressLanguage(VirtualKeyShort.KEY_J);
        WaitBounds(popup, r => r == max);
        WaitTextOf(popup, "TranslateResult", "日本語 1", s);
        AppSession.Press(VirtualKeyShort.ENTER);
        s.AssertText(target, "日本語 1");
        popup = s.OpenPopup();
        Assert.InRange(popup.BoundingRectangle.Width, tree.Width - 1, tree.Width + 1);
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }

    private static void WaitBounds(Window w, Func<System.Drawing.Rectangle, bool> ok)
    {
        Assert.True(Retry.WhileFalse(() => ok(w.BoundingRectangle), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50)).Result,
            $"大きさが期待どおりになりません: {w.BoundingRectangle}");
    }

    /// <summary>TR-01: ポップアップキーの修飾キーを離さずに、続けて言語のキーを押す (Alt+X → Alt を押したまま J と同じ)。</summary>
    [UiFact]
    public void HoldModifiers_ThenLanguageKey()
    {
        using var s = new AppSession(Seed(), FakeClaude());
        using var target = new TargetWindow();
        target.Activate();
        s.WaitIdle();
        VirtualKeyShort[] mods = [VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT];
        Window popup;
        try
        {
            foreach (var m in mods)
            {
                Keyboard.Press(m);
                Thread.Sleep(20);
            }
            Keyboard.Type(VirtualKeyShort.F23);
            var opened = Retry.WhileNull(s.FindPopup, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50)).Result;
            Assert.NotNull(opened);
            popup = opened;
            Thread.Sleep(200); // フォーカスが移るまで
            Keyboard.Type(VirtualKeyShort.KEY_J);
        }
        finally
        {
            foreach (var m in mods)
            {
                Keyboard.Release(m);
                Thread.Sleep(20);
            }
        }
        WaitTextOf(popup, "TranslateResult", "日本語 1", s);
        AppSession.Press(VirtualKeyShort.ENTER);
        s.AssertText(target, "日本語 1");
        s.AssertNoErrorInLog();
    }

    /// <summary>TR-08: 既定 (オフ) では、言語のキーを押しても翻訳の一覧にならず、claude も呼ばない。</summary>
    [UiFact]
    public void Disabled_ByDefault()
    {
        using var s = new AppSession(Seed(), FakeClaude().Replace("enabled = true\n", ""));
        using var target = new TargetWindow();
        target.Activate();
        var popup = s.OpenPopup();
        var size = popup.BoundingRectangle.Size;
        PressLanguage(VirtualKeyShort.KEY_J);
        Thread.Sleep(500);
        Assert.Equal(size, popup.BoundingRectangle.Size);
        Assert.Equal(0, Calls);
        AppSession.Press(VirtualKeyShort.ESCAPE);
    }

    /// <summary>TR-03: 訳が届く前の Enter は、届きしだい貼り付ける。</summary>
    [UiFact]
    public void EnterWhileRunning_PastesWhenReady()
    {
        using var s = new AppSession(Seed(), FakeClaude(waitSeconds: 2));
        using var target = new TargetWindow();
        target.Activate();
        var popup = s.OpenPopup();
        PressLanguage(VirtualKeyShort.KEY_J);
        WaitTextOf(popup, "TranslateResult", "翻訳中", s);
        AppSession.Press(VirtualKeyShort.ENTER);
        WaitTextOf(popup, "TranslateStatus", "届きしだい", s);
        s.AssertText(target, "日本語 1", 10000);
        s.AssertNoErrorInLog();
    }

    /// <summary>TR-05 / TR-06: Esc で中止してツリーに戻り、文字キーは今までどおり絞り込み。エラーは一覧に出る。</summary>
    [UiFact]
    public void Escape_ReturnsToTree_AndErrorIsShown()
    {
        using (var s = new AppSession(Seed(), FakeClaude(waitSeconds: 20)))
        {
            using var target = new TargetWindow();
            target.Activate();
            var popup = s.OpenPopup();
            var size = popup.BoundingRectangle.Size;
            PressLanguage(VirtualKeyShort.KEY_J);
            WaitTextOf(popup, "TranslateResult", "翻訳中", s);
            AppSession.Press(VirtualKeyShort.ESCAPE);
            s.WaitLog("Translate:"); // 中止して終わった
            Assert.Equal(size, popup.BoundingRectangle.Size);
            var p = new PopupView(s, popup);
            p.Filter("j", "jet");
            AppSession.Press(VirtualKeyShort.ENTER);
            s.AssertText(target, "jet text");
        }
        using (var s = new AppSession(Seed(), FakeClaude(error: true)))
        {
            using var target = new TargetWindow();
            target.Activate();
            var popup = s.OpenPopup();
            PressLanguage(VirtualKeyShort.KEY_E);
            WaitTextOf(popup, "TranslateResult", "Not logged in", s);
            FakeClaude();
            AppSession.Press(VirtualKeyShort.F5);
            WaitTextOf(popup, "TranslateResult", "english 1", s);
            AppSession.Press(VirtualKeyShort.ESCAPE);
        }
    }
}
