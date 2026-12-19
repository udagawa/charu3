using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>他のアプリへの貼り付け・マクロ・履歴 (MANUAL-TEST.md の POP / PST / MAC / HIS)。</summary>
[Collection(E2ECollection.Name)]
public class PasteTests
{
    private static readonly (string, string)[] Items =
    [
        ("tdate", "<charuMACRO>$Y/$M/$D</charuMACRO>"),
        ("tsel", "<charuMACRO>「$SEL」</charuMACRO>"),
        ("tclip", "<charuMACRO>[$CLIP]</charuMACRO>"),
        ("tkey", "abc<charuMACRO_KEY>enter</charuMACRO_KEY>def<charuMACRO_KEY>tab;2</charuMACRO_KEY>end"),
        ("tplain", "plain text"),
        ("mail address", "user@example.com"),
    ];

    /// <summary>POP-01 / POP-15 / MAC-01 / PST-01: 絞り込み → Enter で貼り付け、クリップボードは元に戻る。</summary>
    [UiFact]
    public void Enter_PastesMacro_AndRestoresClipboard()
    {
        using var s = new AppSession(TestData.Items(Items), "[general]\nto_clipboard = false");
        using var target = new TargetWindow();
        target.SetClipboard("元の内容");
        target.Activate();

        var p = new PopupView(s, s.OpenPopup());
        p.Filter("tdate", "tdate");
        AppSession.Press(VirtualKeyShort.ENTER);
        Assert.Equal(TestData.Today, target.WaitText(t => t.Length > 0));
        Assert.True(Retry.WhileFalse(() => target.GetClipboard() == "元の内容", TimeSpan.FromSeconds(3)).Result,
            $"クリップボードが元に戻りません: {target.GetClipboard()}");

        // POP-15: あいまい検索 (mlad → mail address)
        p = new PopupView(s, s.OpenPopup());
        p.Filter("mlad", "mail address");
        AppSession.Press(VirtualKeyShort.ENTER);
        Assert.Equal(TestData.Today + "user@example.com", target.WaitText(t => t.EndsWith(".com")));
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-05: Shift+Enter はクリップボードにコピーするだけ (マクロ展開済み)。</summary>
    [UiFact]
    public void ShiftEnter_CopiesOnly()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.SetClipboard("xyz");
        target.Activate();

        var p = new PopupView(s, s.OpenPopup());
        p.Filter("tdate", "tdate");
        AppSession.Chord(VirtualKeyShort.SHIFT, VirtualKeyShort.ENTER);
        Assert.True(Retry.WhileFalse(() => target.GetClipboard() == TestData.Today, TimeSpan.FromSeconds(3)).Result,
            $"クリップボードに日付が入りません: {target.GetClipboard()}");
        Thread.Sleep(500);
        Assert.Equal("", target.Text);
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-02: ダブルクリックで貼り付け。</summary>
    [UiFact]
    public void DoubleClick_Pastes()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.Activate();

        var p = new PopupView(s, s.OpenPopup());
        p.Get("tplain").DoubleClick();
        Assert.Equal("plain text", target.WaitText(t => t.Length > 0));
        s.AssertNoErrorInLog();
    }

    /// <summary>MAC-04: $SEL (UI Automation で選択文字列を取得) で選択範囲を置き換える。</summary>
    [UiFact]
    public void Sel_ReplacesSelection_ByUia()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.Text = "xx abc yy";
        target.Activate();
        target.Select(3, 3);

        var p = new PopupView(s, s.OpenPopup());
        p.Filter("tsel", "tsel");
        AppSession.Press(VirtualKeyShort.ENTER);
        Assert.Equal("xx 「abc」 yy", target.WaitText(t => t.Contains('「')));
        Assert.DoesNotContain("UIA:", s.ReadLog());
        s.AssertNoErrorInLog();
    }

    /// <summary>MAC-05: $SEL (UI Automation を使わずコピーで取得)。後で元のクリップボードに戻る。</summary>
    [UiFact]
    public void Sel_ReplacesSelection_ByCopy()
    {
        using var s = new AppSession(TestData.Items(Items), "[general]\nselection_by_uia = false\nto_clipboard = false");
        using var target = new TargetWindow();
        target.SetClipboard("元の内容");
        target.Text = "xx abc yy";
        target.Activate();
        target.Select(3, 3);

        var p = new PopupView(s, s.OpenPopup());
        p.Filter("tsel", "tsel");
        AppSession.Press(VirtualKeyShort.ENTER);
        var text = target.WaitText(t => t.Contains('「'));
        Assert.True(text == "xx 「abc」 yy", $"{text}\n{s.ReadLog()}");
        Assert.True(Retry.WhileFalse(() => target.GetClipboard() == "元の内容", TimeSpan.FromSeconds(3)).Result,
            $"クリップボードが元に戻りません: {target.GetClipboard()}");
        s.AssertNoErrorInLog();
    }

    /// <summary>MAC-07: $CLIP。</summary>
    [UiFact]
    public void Clip_InsertsClipboard()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.SetClipboard("クリップ内容");
        target.Activate();

        var p = new PopupView(s, s.OpenPopup());
        p.Filter("tclip", "tclip");
        AppSession.Press(VirtualKeyShort.ENTER);
        Assert.Equal("[クリップ内容]", target.WaitText(t => t.EndsWith(']')));
        s.AssertNoErrorInLog();
    }

    /// <summary>MAC-10: キーマクロ (Enter・Tab 2 個)。</summary>
    [UiFact]
    public void KeyMacro_SendsKeys()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.Activate();

        var p = new PopupView(s, s.OpenPopup());
        p.Filter("tkey", "tkey");
        AppSession.Press(VirtualKeyShort.ENTER);
        Assert.Equal("abc\r\ndef\t\tend", target.WaitText(t => t.EndsWith("end")));
        s.AssertNoErrorInLog();
    }

    /// <summary>POP-20: Tab で 2 つチェックして Enter → ツリーの上から順に続けて貼り付け。</summary>
    [UiFact]
    public void Tab_MultiPaste()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.Activate();

        var p = new PopupView(s, s.OpenPopup());
        p.Get("mail address").Select();
        p.WaitSelected("mail address");
        AppSession.Press(VirtualKeyShort.TAB);
        p.Get("tplain").Select();
        p.WaitSelected("tplain");
        AppSession.Press(VirtualKeyShort.TAB);
        AppSession.Press(VirtualKeyShort.ENTER);
        Assert.Equal("plain textuser@example.com", target.WaitText(t => t.EndsWith(".com")));
        s.AssertNoErrorInLog();
    }

    /// <summary>HIS-01 / HIS-02: コピーは履歴に入り、Charu4 の貼り付けは入らない。</summary>
    [UiFact]
    public void Copy_IsRecordedInHistory_ButOwnPasteIsNot()
    {
        using var s = new AppSession(TestData.Items(Items));
        using var target = new TargetWindow();
        target.Text = "履歴テスト1";
        target.Activate();
        target.Select(0, target.Text.Length);
        AppSession.Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_C);
        Thread.Sleep(300);

        var p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["履歴テスト1"], p.ChildTitles(TestData.History));
        // 項目を貼り付け、Shift+Enter でコピーしても履歴は増えない
        p.Filter("tplain", "tplain");
        AppSession.Press(VirtualKeyShort.ENTER);
        target.WaitText(t => t.Contains("plain"));
        p = new PopupView(s, s.OpenPopup());
        p.Filter("tdate", "tdate");
        AppSession.Chord(VirtualKeyShort.SHIFT, VirtualKeyShort.ENTER);
        Thread.Sleep(500);

        p = new PopupView(s, s.OpenPopup());
        Assert.Equal(["履歴テスト1"], p.ChildTitles(TestData.History));
        AppSession.Press(VirtualKeyShort.ESCAPE);
        s.AssertNoErrorInLog();
    }
}
