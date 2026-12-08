using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;

namespace Charu4.UiTests;

/// <summary>ポップアップの表示・キー操作 (MANUAL-TEST.md の ST-02 / HK-01 / HK-02 / POP-03 / POP-04 / POP-07)。</summary>
[Collection(E2ECollection.Name)]
public class PopupSmokeTests
{
    [UiFact]
    public void Popup_Open_Expand_Close()
    {
        using var s = new AppSession();

        // 初期データ: ルートに「履歴」フォルダ、その中に「今日の日付」。開いた時は先頭の「履歴」にフォーカス
        var popup = s.OpenPopup();
        var p = new PopupView(s, popup);
        p.WaitFocus("履歴");
        Assert.Equal(["履歴"], p.RootTitles());

        // ← で閉じ、→ で開き、↓ で中の「今日の日付」へ (POP-03)
        AppSession.Press(VirtualKeyShort.LEFT);
        p.WaitExpanded("履歴", false);
        AppSession.Press(VirtualKeyShort.RIGHT);
        p.WaitExpanded("履歴", true);
        Assert.Equal(["今日の日付"], p.ChildTitles("履歴"));
        AppSession.Press(VirtualKeyShort.DOWN);
        p.WaitFocus("今日の日付");

        // Esc で閉じる (POP-04)
        AppSession.Press(VirtualKeyShort.ESCAPE);
        Assert.True(AppSession.WaitHidden(popup), "Esc でポップアップが閉じません");

        // もう一度開くと、選択位置が保たれている (POP-07)
        popup = s.OpenPopup();
        p = new PopupView(s, popup);
        p.WaitFocus("今日の日付");

        // 表示中にもう一度ホットキーを押すと閉じる (HK-02)
        AppSession.PressPopupHotKey();
        Assert.True(AppSession.WaitHidden(popup), "表示中のホットキーでポップアップが閉じません");

        s.AssertNoErrorInLog();
    }
}
