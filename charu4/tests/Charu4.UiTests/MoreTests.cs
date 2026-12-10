using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>画像の履歴・マクロの挿入 (MANUAL-TEST.md の HIS-09 / HIS-12 / EDIT-05)。</summary>
[Collection(E2ECollection.Name)]
public class MoreTests
{
    /// <summary>HIS-09 / HIS-12: コピーした画像は「[画像] 幅×高さ」で記録される。設定でオフにすると記録しない。</summary>
    [UiFact]
    public void ImageHistory()
    {
        using (var s = new AppSession(TestData.Build(b => b.HistoryFolder())))
        using (var target = new TargetWindow())
        {
            target.SetClipboardImage(64, 48);
            Thread.Sleep(800);
            var p = new PopupView(s, s.OpenPopup());
            Assert.True(Retry.WhileFalse(() => p.ChildTitles(TestData.History).Length == 1, TimeSpan.FromSeconds(3)).Result);
            var title = p.ChildTitles(TestData.History)[0];
            Assert.StartsWith("[画像] 64", title);
            Assert.Contains("48", title);
            AppSession.Press(VirtualKeyShort.ESCAPE);
            s.AssertNoErrorInLog();
        }

        using (var s = new AppSession(TestData.Build(b => b.HistoryFolder()), "[general]\nrecord_image = false"))
        using (var target = new TargetWindow())
        {
            target.SetClipboardImage(64, 48);
            Thread.Sleep(800);
            var p = new PopupView(s, s.OpenPopup());
            Assert.Empty(p.ChildTitles(TestData.History));
            AppSession.Press(VirtualKeyShort.ESCAPE);
            s.AssertNoErrorInLog();
        }
    }

    /// <summary>EDIT-05: 「マクロを挿入」でテキストのカーソル位置にテンプレートが入る。プラグインの項目も並ぶ。</summary>
    [UiFact]
    public void InsertMacroTemplate()
    {
        using var s = new AppSession(TestData.Items(("alpha", "a")));
        new PopupView(s, s.OpenPopup());
        AppSession.PressApps();
        AppSession.InvokeMenuItem(s.WaitContextMenu(), "データを追加");
        var dlg = s.WaitWindow("データの追加");
        var data = dlg.FindFirstDescendant(cf => cf.ByAutomationId("DataBox"))!.AsTextBox();
        var combo = dlg.FindFirstDescendant(cf => cf.ByAutomationId("MacroTemplateCombo"))!.AsComboBox();

        void Insert(string name)
        {
            combo.Expand();
            Thread.Sleep(300);
            var item = combo.Items.FirstOrDefault(i => i.Name == name);
            Assert.True(item is not null, $"「{name}」がありません: {string.Join(", ", combo.Items.Select(i => i.Name))}");
            item!.Select();
            combo.Collapse();
            Thread.Sleep(300);
        }

        combo.Expand();
        Thread.Sleep(300);
        var names = combo.Items.Select(i => i.Name).ToArray();
        combo.Collapse();
        foreach (var plugin in new[] { "プラグイン: 文字列入力", "プラグイン: 辞書置換", "プラグイン: テキスト変換", "プラグイン: URL エンコード", "プラグイン: メッセージ送信" })
        {
            Assert.Contains(names, n => n.StartsWith(plugin, StringComparison.Ordinal));
        }

        Insert("西暦4桁");
        Insert("和暦");
        Insert("C#: 選択文字列を大文字");
        var text = data.Text;
        Assert.Contains("<charuMACRO>$Y/$M/$D</charuMACRO>", text);
        Assert.Contains("<charuMACRO>$WG$WY年$M月$D日</charuMACRO>", text);
        Assert.Contains("<charuCS>Sel.ToUpper()</charuCS>", text);
        Assert.True(text.IndexOf("$Y/$M/$D", StringComparison.Ordinal) < text.IndexOf("$WG", StringComparison.Ordinal), "挿入した順に並びません: " + text);
        AppSession.ClickButton(dlg, "キャンセル");
        s.AssertNoErrorInLog();
    }
}
