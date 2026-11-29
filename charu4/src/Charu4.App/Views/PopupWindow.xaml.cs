using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using Charu4.Core.Data;
using Charu4.Interop;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using VirtualKey = Windows.System.VirtualKey;

namespace Charu4.Views;

/// <summary>ツリーのポップアップ (旧 CMyTreeDialog + CCharu3Tree の UI 部分)。</summary>
public sealed partial class PopupWindow : Window
{
    private readonly AppController _app;
    private readonly ObservableCollection<NodeViewModel> _nodes = new();
    private readonly Dictionary<DataItem, NodeViewModel> _map = new();
    private PopupVisual _visual = new();
    private bool _visible;
    private bool _modal;
    private bool _menuOpen;
    private bool _altDown;
    private bool _checkMode;
    private bool _destroying;
    private DataItem? _copySource;

    // クイックアクセス
    private string _quickKey = "";
    private string _filter = "";
    private long _quickLast;
    private NodeViewModel? _quickItem;
    private readonly DispatcherQueueTimer _quickTimer;

    public nint Hwnd { get; }

    internal PopupWindow(AppController app)
    {
        _app = app;
        InitializeComponent();
        Hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        Tree.ItemsSource = _nodes;

        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(true, false);
        presenter.IsAlwaysOnTop = true;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsResizable = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, e) =>
        {
            if (!_destroying)
            {
                e.Cancel = true;
                Close(false);
            }
        };
        AppWindow.Changed += AppWindow_Changed;
        Activated += PopupWindow_Activated;

        _quickTimer = DispatcherQueue.CreateTimer();
        _quickTimer.IsRepeating = false;
        _quickTimer.Tick += (_, _) => QuickTimerElapsed();
        ApplyVisual();
    }

    private Core.Settings.Charu4Settings Settings => _app.Settings;
    private DataTree DataTree => _app.Tree;

    private NodeViewModel? Selected => Tree.SelectedItem as NodeViewModel;

    // =====================================================================
    // 表示・非表示
    // =====================================================================

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    /// <summary>指定位置のモニターの拡大率 (96dpi = 1.0)。</summary>
    internal static double ScaleAt(int x, int y)
    {
        var mon = Native.MonitorFromPoint(new Native.POINT { X = x, Y = y }, Native.MONITOR_DEFAULTTONEAREST);
        if (GetDpiForMonitor(mon, 0, out var dpi, out _) == 0 && dpi > 0)
        {
            return dpi / 96.0;
        }
        return 1.0;
    }

    internal void ApplyVisual()
    {
        _visual = PopupVisual.From(Settings.Visual);
        RootBorder.Background = _visual.Back;
        RootBorder.BorderBrush = _visual.Border;
        Tree.Background = _visual.Back;
        if (_visible)
        {
            Rebuild(Selected?.Item);
        }
    }

    internal void ShowPopup(int x, int y, int w, int h, bool keepSelection, DataItem? openItem)
    {
        if (!Settings.Popup.HoldFolder)
        {
            DataTree.CloseAll(DataTree.Roots);
        }
        DataItem? select = null;
        if (openItem is not null)
        {
            for (var p = openItem; p is not null; p = p.Parent)
            {
                if (p.IsFolder)
                {
                    p.IsOpen = true;
                }
            }
            select = openItem.Children.FirstOrDefault() ?? openItem;
        }
        else if (keepSelection && Settings.SelectId >= 0)
        {
            select = DataTree.FindById(Settings.SelectId);
            for (var p = select?.Parent; p is not null; p = p.Parent)
            {
                p.IsOpen = true;
            }
        }
        select ??= DataTree.Roots.FirstOrDefault();

        SetCheckMode(false);
        _quickKey = "";
        ResetFilter();
        Rebuild(select);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, Math.Max(w, 120), Math.Max(h, 80)));
        _visible = true;
        AppWindow.Show(true);
        Activate();
        FocusInfo.ForceForeground(Hwnd);
        FocusSelected();
    }

    internal void CancelPopup()
    {
        Close(false);
    }

    internal void ReloadTree()
    {
        _copySource = null;
        if (_visible)
        {
            Rebuild(null);
        }
    }

    internal void RefreshIfVisible()
    {
        if (_visible && !_modal)
        {
            Rebuild(Selected?.Item);
        }
    }

    internal void DestroyPopup()
    {
        _destroying = true;
        try
        {
            Close();
        }
        catch
        {
            // 終了時は無視
        }
    }

    /// <summary>ポップアップを閉じて結果を本体に渡す (旧 enterData / closePopup)。</summary>
    private void Close(bool ok, NodeViewModel? enter = null)
    {
        if (!_visible)
        {
            return;
        }
        _visible = false;
        _quickTimer.Stop();
        bool filtered = _filter.Length > 0;
        var selected = enter ?? Selected;
        var checkedItems = _checkMode
            ? VisibleOrAll(_nodes).Where(n => n.IsChecked && n.Item.IsData).Select(n => n.Item).ToList()
            : new List<DataItem>();
        if (selected is not null)
        {
            Settings.SelectId = selected.Item.Id;
        }
        SetCheckMode(false);
        ResetFilter();
        if (filtered)
        {
            Rebuild(selected?.Item); // 次回表示用にツリー表示に戻す
        }
        AppWindow.Hide();
        var result = new PopupResult(ok, ok ? selected?.Item : null, ok ? checkedItems : Array.Empty<DataItem>());
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => _app.OnPopupClosed(result));
    }

    private void PopupWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated && _visible && !_modal && !_menuOpen)
        {
            Close(false);
        }
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidSizeChange && _visible)
        {
            var pos = sender.Position;
            double scale = ScaleAt(pos.X, pos.Y);
            Settings.PopupWidth = (int)(sender.Size.Width / scale);
            Settings.PopupHeight = (int)(sender.Size.Height / scale);
        }
    }

    // =====================================================================
    // ツリー構築
    // =====================================================================

    private void Rebuild(DataItem? select)
    {
        _map.Clear();
        _nodes.Clear();
        bool filtering = _filter.Length > 0;
        var items = filtering ? DataTree.Filter(_filter) : DataTree.Roots.ToList();
        foreach (var it in items)
        {
            _nodes.Add(Build(it, null));
        }
        // 絞り込み中は平らな一覧なので並べ替え・D&D は無効
        Tree.CanDragItems = !filtering;
        Tree.CanReorderItems = !filtering;
        Tree.AllowDrop = !filtering;
        FilterEmpty.Visibility = filtering && _nodes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (select is not null && _map.TryGetValue(select, out var vm))
        {
            Tree.SelectedItem = vm;
        }
        else if (_nodes.Count > 0)
        {
            Tree.SelectedItem = _nodes[0];
        }
    }

    private NodeViewModel Build(DataItem item, NodeViewModel? parent)
    {
        var vm = new NodeViewModel(item, parent, _visual, Settings.Visual.ToolTip) { CheckMode = _checkMode };
        _map[item] = vm;
        foreach (var c in item.Children)
        {
            vm.Children.Add(Build(c, vm));
        }
        return vm;
    }

    private void Select(NodeViewModel? vm)
    {
        if (vm is null)
        {
            return;
        }
        for (var p = vm.Parent; p is not null; p = p.Parent)
        {
            p.IsExpanded = true;
        }
        Tree.SelectedItem = vm;
        FocusSelected();
    }

    private void Select(DataItem? item)
    {
        if (item is not null && _map.TryGetValue(item, out var vm))
        {
            Select(vm);
        }
    }

    private void FocusSelected()
    {
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            var vm = Selected;
            if (vm is not null && Tree.ContainerFromItem(vm) is TreeViewItem tvi)
            {
                tvi.StartBringIntoView();
                tvi.Focus(FocusState.Keyboard);
            }
            else
            {
                Tree.Focus(FocusState.Keyboard);
            }
        });
    }

    /// <summary>展開状態に従った表示順のノード。</summary>
    private static IEnumerable<NodeViewModel> Visible(IEnumerable<NodeViewModel> nodes)
    {
        foreach (var n in nodes)
        {
            yield return n;
            if (n.IsExpanded)
            {
                foreach (var c in Visible(n.Children))
                {
                    yield return c;
                }
            }
        }
    }

    private static IEnumerable<NodeViewModel> VisibleOrAll(IEnumerable<NodeViewModel> nodes)
    {
        foreach (var n in nodes)
        {
            yield return n;
            foreach (var c in VisibleOrAll(n.Children))
            {
                yield return c;
            }
        }
    }

    private void AfterEdit(DataItem? select)
    {
        Rebuild(select);
        FocusSelected();
        _app.NotifyTreeEdited();
    }

    // =====================================================================
    // 決定・チェック
    // =====================================================================

    private void Enter(NodeViewModel vm)
    {
        if (vm.Item.IsData || (_checkMode && vm.IsChecked))
        {
            Close(true, vm);
        }
        else
        {
            vm.IsExpanded = !vm.IsExpanded;
        }
    }

    private void SetCheckMode(bool on)
    {
        _checkMode = on;
        foreach (var n in VisibleOrAll(_nodes))
        {
            n.CheckMode = on;
            if (!on)
            {
                n.IsChecked = false;
            }
        }
    }

    /// <summary>チェックを切り替える。フォルダは子孫もまとめて (旧 checkItem)。</summary>
    private void ToggleCheck(NodeViewModel? vm)
    {
        if (vm is null)
        {
            return;
        }
        if (!_checkMode)
        {
            SetCheckMode(true);
        }
        bool on = !vm.IsChecked;
        vm.IsChecked = on;
        if (vm.Item.IsFolder)
        {
            foreach (var c in VisibleOrAll(vm.Children))
            {
                c.IsChecked = on;
            }
        }
    }

    private void Item_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NodeViewModel vm && vm.Item.IsData)
        {
            e.Handled = true;
            _quickTimer.Stop();
            Close(true, vm);
        }
    }

    /// <summary>アイコンをクリックしたらワンタイム項目をロック (旧 OnClickMyTree)。</summary>
    private void Icon_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NodeViewModel vm && vm.Item.IsOneTime)
        {
            DataTree.SetKind(vm.Item, DataKind.Lock);
            vm.Refresh();
            _app.NotifyTreeEdited();
        }
    }

    private void Tree_Expanding(TreeView sender, TreeViewExpandingEventArgs args)
    {
        if (Settings.Popup.SingleExpand && args.Item is NodeViewModel vm)
        {
            var siblings = vm.Parent?.Children ?? _nodes;
            foreach (var s in siblings)
            {
                if (s != vm && s.IsExpanded)
                {
                    s.IsExpanded = false;
                }
            }
        }
    }

    // =====================================================================
    // キー操作
    // =====================================================================

    private static bool Down(VirtualKey key)
    {
        return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    }

    private void Tree_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_modal || !_visible)
        {
            return;
        }
        _altDown = e.Key == VirtualKey.Menu;
        bool shift = Down(VirtualKey.Shift), ctrl = Down(VirtualKey.Control);
        var cur = Selected;
        var visible = Visible(_nodes).ToList();
        int idx = cur is null ? -1 : visible.IndexOf(cur);

        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                if (_filter.Length > 0)
                {
                    EndFilter();
                }
                else
                {
                    Close(false);
                }
                return;
            case VirtualKey.Enter:
                e.Handled = true;
                _quickTimer.Stop();
                if (cur is not null)
                {
                    Enter(cur);
                }
                return;
            case VirtualKey.Space:
                e.Handled = true;
                _quickTimer.Stop();
                if (visible.Count == 0)
                {
                    return;
                }
                if (ctrl)
                {
                    ToggleCheck(cur);
                    Select(visible[Math.Min(idx + 1, visible.Count - 1)]);
                }
                else if (shift)
                {
                    Select(visible[idx <= 0 ? visible.Count - 1 : idx - 1]);
                }
                else
                {
                    Select(visible[idx < 0 || idx + 1 >= visible.Count ? 0 : idx + 1]);
                }
                return;
            case VirtualKey.Tab:
                e.Handled = true;
                ToggleCheck(cur);
                return;
            case VirtualKey.Delete:
                e.Handled = true;
                _quickTimer.Stop();
                DeleteSelected();
                return;
            case VirtualKey.Z when ctrl:
                e.Handled = true;
                _quickTimer.Stop();
                UndoDelete();
                return;
            case VirtualKey.F1:
                e.Handled = true;
                ShowInfo(cur);
                return;
            case VirtualKey.F2:
                e.Handled = true;
                _quickTimer.Stop();
                Rename(cur);
                return;
            case VirtualKey.F3:
                e.Handled = true;
                if (shift)
                {
                    OpenSearch();
                }
                else
                {
                    SearchNext();
                }
                return;
            case VirtualKey.Application:
                e.Handled = true;
                ShowMenu(cur, null);
                return;
            case VirtualKey.Up:
            case VirtualKey.Down:
                _quickTimer.Stop();
                if (shift && cur is not null)
                {
                    // Shift+↑↓: 次の (子を持つ) フォルダへ
                    int step = e.Key == VirtualKey.Down ? 1 : -1;
                    for (int i = idx + step; i >= 0 && i < visible.Count; i += step)
                    {
                        if (visible[i].Children.Count > 0)
                        {
                            e.Handled = true;
                            Select(visible[i]);
                            break;
                        }
                    }
                }
                return;
            case VirtualKey.Left:
                _quickTimer.Stop();
                if (shift && cur is not null)
                {
                    e.Handled = true;
                    var top = cur;
                    while (top.Parent is not null)
                    {
                        top = top.Parent;
                    }
                    Select(top);
                }
                return;
        }
    }

    private void Tree_KeyUp(object sender, KeyRoutedEventArgs e)
    {
        // Alt 単独押しでメニュー (旧 WM_SYSKEYUP)
        if (e.Key == VirtualKey.Menu && _altDown && _visible && !_modal)
        {
            _altDown = false;
            e.Handled = true;
            ShowMenu(Selected, null);
        }
    }

    /// <summary>クイックアクセス (旧 quickAccess): タイトルの先頭文字で項目にジャンプ。</summary>
    private void Tree_CharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs args)
    {
        if (_modal || !_visible || char.IsControl(args.Character) || args.Character == ' ' || Down(VirtualKey.Control) || Down(VirtualKey.Menu))
        {
            return;
        }
        if (Settings.Popup.TypeToFilter)
        {
            args.Handled = true;
            StartFilter(args.Character.ToString());
            return;
        }
        long now = Environment.TickCount64;
        if (now - _quickLast > Settings.Popup.QuickTime)
        {
            _quickKey = "";
        }
        _quickLast = now;
        var ch = args.Character.ToString();
        _quickKey += Settings.Popup.QuickIgnoreCase ? ch.ToLowerInvariant() : ch;
        var start = Selected?.Item ?? DataTree.Roots.FirstOrDefault();
        var found = DataTree.SearchTitlePrefix(start, _quickKey, Settings.Popup.QuickIgnoreCase);
        if (found is not null && _map.TryGetValue(found, out var vm))
        {
            args.Handled = true;
            _quickItem = vm;
            Select(vm);
            if (Settings.Popup.QuickEnter)
            {
                _quickTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(Settings.Popup.QuickTime, 50));
                _quickTimer.Start();
            }
        }
    }

    // =====================================================================
    // 絞り込み (I8)
    // =====================================================================

    /// <summary>文字入力で絞り込みを開始。以降の入力は FilterBox (IME 可) が受ける。</summary>
    private void StartFilter(string first)
    {
        FilterBox.Visibility = Visibility.Visible;
        FilterBox.Text = FilterBox.Text + first;
        FilterBox.SelectionStart = FilterBox.Text.Length;
        FilterBox.Focus(FocusState.Keyboard);
    }

    /// <summary>絞り込みを解除してツリー表示に戻す (選択中の項目は維持)。</summary>
    private void EndFilter()
    {
        var keep = Selected?.Item;
        ResetFilter();
        Rebuild(keep);
        Select(keep);
        FocusSelected();
    }

    private void ResetFilter()
    {
        _filter = "";
        FilterBox.Text = "";
        FilterBox.Visibility = Visibility.Collapsed;
        FilterEmpty.Visibility = Visibility.Collapsed;
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_visible)
        {
            return;
        }
        var text = FilterBox.Text;
        if (text.Length == 0)
        {
            if (_filter.Length == 0)
            {
                return; // ResetFilter による変更
            }
            EndFilter();
            return;
        }
        if (text == _filter)
        {
            return;
        }
        _filter = text;
        Rebuild(null);
    }

    private void FilterBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_modal || !_visible)
        {
            return;
        }
        int idx = Selected is { } cur ? _nodes.IndexOf(cur) : -1;
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                EndFilter();
                return;
            case VirtualKey.Enter:
                e.Handled = true;
                if (Selected is { } vm)
                {
                    Enter(vm);
                }
                return;
            case VirtualKey.Down:
            case VirtualKey.Up:
                e.Handled = true;
                if (_nodes.Count > 0)
                {
                    int next = e.Key == VirtualKey.Down ? Math.Min(idx + 1, _nodes.Count - 1) : Math.Max(idx - 1, 0);
                    Tree.SelectedItem = _nodes[next];
                    if (Tree.ContainerFromItem(_nodes[next]) is TreeViewItem tvi)
                    {
                        tvi.StartBringIntoView();
                    }
                }
                return;
            case VirtualKey.Tab:
                e.Handled = true;
                ToggleCheck(Selected);
                return;
        }
    }

    /// <summary>クイックアクセス確定 (一定時間入力が無ければ決定)。</summary>
    private void QuickTimerElapsed()
    {
        var vm = _quickItem;
        _quickItem = null;
        if (vm is null || !_visible || _modal)
        {
            return;
        }
        if (vm.Item.IsData)
        {
            Close(true, vm);
        }
        else
        {
            vm.IsExpanded = true;
        }
    }

    // =====================================================================
    // ドラッグ＆ドロップ
    // =====================================================================

    private void Tree_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
    {
        var parentVm = args.NewParentItem as NodeViewModel;
        foreach (var o in args.Items)
        {
            if (o is not NodeViewModel vm)
            {
                continue;
            }
            var list = parentVm?.Children ?? _nodes;
            int index = list.IndexOf(vm);
            var parent = parentVm?.Item;
            if (index < 0 || (parent is not null && (!parent.IsFolder || DataTree.IsAncestorOrSelf(vm.Item, parent))))
            {
                continue;
            }
            DataTree.Insert(vm.Item, parent, index);
        }
        AfterEdit((args.Items.FirstOrDefault() as NodeViewModel)?.Item);
    }

    // =====================================================================
    // メニュー (旧 IDR_LISTMENU)
    // =====================================================================

    private void Tree_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (_modal)
        {
            return;
        }
        var vm = (e.OriginalSource as FrameworkElement)?.DataContext as NodeViewModel;
        if (vm is not null)
        {
            Tree.SelectedItem = vm;
        }
        e.Handled = true;
        ShowMenu(vm, e.GetPosition(Tree));
    }

    private void ShowMenu(NodeViewModel? vm, Windows.Foundation.Point? at)
    {
        var item = vm?.Item;
        var menu = new MenuFlyout();
        MenuFlyoutItem Add(IList<MenuFlyoutItemBase> items, string text, Action action, bool enabled = true, string? accel = null)
        {
            var mi = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            if (accel is not null)
            {
                mi.KeyboardAcceleratorTextOverride = accel;
            }
            mi.Click += (_, _) => action();
            items.Add(mi);
            return mi;
        }

        var icon = new MenuFlyoutSubItem { Text = "アイコンを変更(I)", IsEnabled = item?.IsData == true };
        foreach (var (name, kind) in new[]
        {
            ("ロック項目", IconKind.Default), ("日付 時間系", IconKind.Date), ("ファイル実行", IconKind.Exe),
            ("関連付け実行", IconKind.Relate), ("文字列選択", IconKind.Select), ("クリップボード", IconKind.Clip),
            ("キー押下", IconKind.Key), ("C# マクロ", IconKind.CSharp),
        })
        {
            Add(icon.Items, name, () => ChangeIcon(vm, kind));
        }
        menu.Items.Add(icon);

        var sub = new MenuFlyoutSubItem { Text = "項目処理(S)" };
        Add(sub.Items, "ロックする(L)", () => ChangeKind(vm, DataKind.Lock), item?.IsOneTime == true);
        Add(sub.Items, "ワンタイム項目にする(N)", () => ChangeKind(vm, DataKind.OneTime), item?.IsLock == true);
        sub.Items.Add(new MenuFlyoutSeparator());
        Add(sub.Items, "検索(F)", OpenSearch, true, "Shift+F3");
        sub.Items.Add(new MenuFlyoutSeparator());
        Add(sub.Items, "インポート(I)...", () => Import(vm));
        Add(sub.Items, "エクスポート(X)...", () => RunModal(() => _app.ExportItem(item!)), item is not null);
        menu.Items.Add(sub);

        Add(menu.Items, _checkMode ? "複数ペーストを解除(H)" : "複数ペースト(H)", () =>
        {
            if (_checkMode)
            {
                SetCheckMode(false);
            }
            else
            {
                ToggleCheck(vm);
            }
        }, true, "Tab");
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu.Items, "データを追加(A)...", () => AddData(vm));
        Add(menu.Items, "新規フォルダを作る(N)", () => NewFolder(vm));
        Add(menu.Items, "データをコピー(C)", () => _copySource = item, item is not null);
        Add(menu.Items, "データを貼り付け(P)", () => PasteCopy(vm), _copySource is not null);
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu.Items, "削除(D)", DeleteSelected, item is not null, "Del");
        Add(menu.Items, "フォルダの内容をクリア(F)", () => ClearFolder(vm), item?.IsFolder == true);
        Add(menu.Items, "削除を元に戻す(U)", UndoDelete, DataTree.CanUndo, "Ctrl+Z");
        Add(menu.Items, "名前の変更(M)", () => Rename(vm), item is not null, "F2");
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu.Items, "設定(O)...", OpenSettings);
        Add(menu.Items, "プロパティ(R)...", () => EditData(vm), item is not null);

        _menuOpen = true;
        menu.Closed += (_, _) =>
        {
            _menuOpen = false;
            if (_visible && !_modal)
            {
                FocusSelected();
            }
        };
        FrameworkElement target = Tree;
        Windows.Foundation.Point pos;
        if (at is { } p)
        {
            pos = p;
        }
        else if (vm is not null && Tree.ContainerFromItem(vm) is TreeViewItem tvi)
        {
            target = tvi;
            pos = new Windows.Foundation.Point(8, tvi.ActualHeight);
        }
        else
        {
            pos = new Windows.Foundation.Point(8, 8);
        }
        menu.ShowAt(target, new FlyoutShowOptions { Position = pos });
    }

    // =====================================================================
    // 各操作
    // =====================================================================

    /// <summary>別ウィンドウのダイアログ中はポップアップを閉じない。</summary>
    private void RunModal(Action action)
    {
        _modal = true;
        try
        {
            action();
        }
        finally
        {
            _modal = false;
            Reactivate();
        }
    }

    private void Reactivate()
    {
        if (_visible)
        {
            Activate();
            FocusInfo.ForceForeground(Hwnd);
            FocusSelected();
        }
    }

    private void BeginModal()
    {
        _modal = true;
    }

    private void EndModal(DataItem? select)
    {
        _modal = false;
        AfterEdit(select);
        Reactivate();
    }

    private void AddData(NodeViewModel? vm)
    {
        BeginModal();
        bool asChild = vm?.Item.IsFolder == true && vm.IsExpanded;
        Dialogs.ShowAddData(_app, vm?.Item, asChild, added => EndModal(added ?? vm?.Item));
    }

    private void EditData(NodeViewModel? vm)
    {
        if (vm is null)
        {
            return;
        }
        BeginModal();
        Dialogs.ShowEditData(_app, vm.Item, _ =>
        {
            _app.SetAppendHotKeysLater();
            EndModal(vm.Item);
        });
    }

    private void NewFolder(NodeViewModel? vm)
    {
        var f = DataTree.AddFolder(vm?.Item, "新しいフォルダ");
        AfterEdit(f);
        if (_map.TryGetValue(f, out var nvm))
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => Rename(nvm));
        }
    }

    private void PasteCopy(NodeViewModel? vm)
    {
        if (_copySource is null)
        {
            return;
        }
        if (vm is not null && DataTree.IsAncestorOrSelf(_copySource, vm.Item) && _copySource != vm.Item)
        {
            RunModal(() => Win32Dialogs.Show("フォルダを自分自身の中にはコピーできません。", Win32Dialogs.MB_OK | Win32Dialogs.MB_ICONWARNING, Hwnd));
            return;
        }
        var copy = DataTree.PasteCopy(_copySource, vm?.Item);
        copy.Title += " のコピー";
        AfterEdit(copy);
    }

    private void DeleteSelected()
    {
        var vm = Selected;
        if (vm is null)
        {
            return;
        }
        bool ok = false;
        RunModal(() =>
        {
            ok = Win32Dialogs.Show($"「{vm.Item.Title}」を削除しますか?", Win32Dialogs.MB_YESNO | Win32Dialogs.MB_ICONWARNING, Hwnd) == Win32Dialogs.IDYES;
            if (ok && vm.Item.IsFolder && vm.Item.Children.Count > 0)
            {
                ok = Win32Dialogs.Show("フォルダの中身もすべて削除されます。よろしいですか?", Win32Dialogs.MB_YESNO | Win32Dialogs.MB_ICONWARNING, Hwnd) == Win32Dialogs.IDYES;
            }
        });
        if (!ok)
        {
            return;
        }
        var visible = Visible(_nodes).ToList();
        int idx = visible.IndexOf(vm);
        var next = visible.Skip(idx + 1).FirstOrDefault(n => !DataTree.IsAncestorOrSelf(vm.Item, n.Item))
            ?? (idx > 0 ? visible[idx - 1] : null);
        if (_copySource is not null && DataTree.IsAncestorOrSelf(vm.Item, _copySource))
        {
            _copySource = null;
        }
        DataTree.DeleteUndoable(vm.Item);
        AfterEdit(next?.Item);
        _app.SetAppendHotKeysLater();
    }

    private void ClearFolder(NodeViewModel? vm)
    {
        if (vm is null || !vm.Item.IsFolder)
        {
            return;
        }
        bool ok = false;
        RunModal(() => ok = Win32Dialogs.Show($"「{vm.Item.Title}」の中身をすべて削除しますか?", Win32Dialogs.MB_YESNO | Win32Dialogs.MB_ICONWARNING, Hwnd) == Win32Dialogs.IDYES);
        if (ok)
        {
            DataTree.ClearFolderUndoable(vm.Item);
            AfterEdit(vm.Item);
        }
    }

    /// <summary>削除を元に戻す (Ctrl+Z)。</summary>
    private void UndoDelete()
    {
        var restored = DataTree.Undo();
        if (restored is null)
        {
            return;
        }
        AfterEdit(restored);
        _app.SetAppendHotKeysLater();
    }

    private void ChangeKind(NodeViewModel? vm, DataKind kind)
    {
        if (vm is null)
        {
            return;
        }
        DataTree.SetKind(vm.Item, kind);
        vm.Refresh();
        _app.NotifyTreeEdited();
    }

    private void ChangeIcon(NodeViewModel? vm, IconKind icon)
    {
        if (vm is null)
        {
            return;
        }
        DataTree.Edit(vm.Item, i => i.Icon = icon);
        vm.Refresh();
        _app.NotifyTreeEdited();
    }

    private void Import(NodeViewModel? vm)
    {
        DataItem? top = null;
        RunModal(() => top = _app.ImportFile(vm?.Item, asRoot: false));
        AfterEdit(top ?? vm?.Item);
    }

    private void OpenSettings()
    {
        _modal = true;
        _app.ShowSettings(() =>
        {
            _modal = false;
            Reactivate();
        });
    }

    private void OpenSearch()
    {
        BeginModal();
        Dialogs.ShowSearch(_app, Selected?.Item, found => EndModal(found ?? Selected?.Item));
    }

    private void SearchNext()
    {
        if (Settings.SearchKey.Length == 0)
        {
            OpenSearch();
            return;
        }
        var found = DataTree.Search((SearchKind)Settings.SearchKind, (SearchLogic)Settings.SearchLogic, Settings.SearchKey, Selected?.Item);
        if (found is not null)
        {
            Select(found);
        }
    }

    /// <summary>F2: 名前の変更 (インライン)。</summary>
    private void Rename(NodeViewModel? vm)
    {
        if (vm is null || Tree.ContainerFromItem(vm) is not TreeViewItem tvi)
        {
            return;
        }
        var box = new TextBox { Text = vm.Item.Title, MinWidth = 180, AcceptsReturn = false };
        var fly = new Flyout { Content = box, Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        bool commit = false;
        box.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                commit = true;
                e.Handled = true;
                fly.Hide();
            }
        };
        fly.Opened += (_, _) =>
        {
            box.Focus(FocusState.Keyboard);
            box.SelectAll();
        };
        fly.Closed += (_, _) =>
        {
            _menuOpen = false;
            if (commit && box.Text.Length > 0 && box.Text != vm.Item.Title)
            {
                DataTree.Edit(vm.Item, i => i.Title = box.Text);
                vm.Refresh();
                _app.NotifyTreeEdited();
            }
            FocusSelected();
        };
        _menuOpen = true;
        fly.ShowAt(tvi);
    }

    /// <summary>F1: 内容表示。</summary>
    private void ShowInfo(NodeViewModel? vm)
    {
        if (vm is null || Tree.ContainerFromItem(vm) is not TreeViewItem tvi || vm.ToolTip is not string text)
        {
            return;
        }
        var fly = new Flyout
        {
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 480, IsTextSelectionEnabled = true },
            Placement = FlyoutPlacementMode.Right,
        };
        _menuOpen = true;
        fly.Closed += (_, _) =>
        {
            _menuOpen = false;
            FocusSelected();
        };
        fly.ShowAt(tvi);
    }
}
