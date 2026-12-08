using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;

namespace Charu4.UiTests;

/// <summary>ポップアップ (ツリー) を UI Automation で読む。ツリー項目の名前は項目のタイトル。</summary>
public sealed class PopupView(AppSession s, Window window)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public Window Window => window;

    public Tree Tree => window.FindFirstDescendant(cf => cf.ByAutomationId("Tree"))?.AsTree()
        ?? throw new InvalidOperationException("ツリーがありません");

    public TreeItem? Find(string title)
    {
        return Tree.FindFirstDescendant(cf => cf.ByControlType(ControlType.TreeItem).And(cf.ByName(title)))?.AsTreeItem();
    }

    public TreeItem Get(string title)
    {
        var item = Retry.WhileNull(() => Find(title), Timeout).Result;
        Assert.True(item is not null, $"「{title}」がありません。ルート: {string.Join(", ", RootTitles())}");
        return item!;
    }

    public string[] RootTitles()
    {
        return Tree.FindAllChildren(cf => cf.ByControlType(ControlType.TreeItem)).Select(e => e.Name).ToArray();
    }

    public string[] ChildTitles(string folder)
    {
        return Get(folder).FindAllChildren(cf => cf.ByControlType(ControlType.TreeItem)).Select(e => e.Name).ToArray();
    }

    /// <summary>キーボードフォーカスのある要素の名前。</summary>
    public string? FocusedName()
    {
        try
        {
            return s.Automation.FocusedElement()?.Name;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>選択中の項目のタイトル (絞り込み中はフォーカスが入力欄にあるので、選択で見る)。</summary>
    public string? SelectedName()
    {
        try
        {
            return Tree.FindAllDescendants(cf => cf.ByControlType(ControlType.TreeItem))
                .FirstOrDefault(e => e.Patterns.SelectionItem.PatternOrDefault?.IsSelected.ValueOrDefault == true)?.Name;
        }
        catch
        {
            return null;
        }
    }

    public void WaitSelected(string title)
    {
        Assert.True(Retry.WhileFalse(() => SelectedName() == title, Timeout).Result,
            $"「{title}」が選択されていません (選択: {SelectedName()})");
    }

    /// <summary>文字を打って絞り込み、title の項目が選ばれるのを待つ。</summary>
    public void Filter(string text, string title)
    {
        AppSession.Type(text);
        WaitSelected(title);
    }

    public void WaitFocus(string title)
    {
        Assert.True(Retry.WhileFalse(() => FocusedName() == title, Timeout).Result,
            $"「{title}」にフォーカスがありません (フォーカス: {FocusedName()})");
    }

    public void WaitExpanded(string folder, bool expanded)
    {
        var want = expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;
        Assert.True(Retry.WhileFalse(() => Get(folder).ExpandCollapseState == want, Timeout).Result,
            $"「{folder}」が {want} になりません ({Get(folder).ExpandCollapseState})");
    }
}
