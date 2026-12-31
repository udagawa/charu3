using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Charu4.Core.Data;
using Charu4.Core.Settings;
using Charu4.Interop;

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
    private bool _contextMenuOpen;
    private Action? _afterMenu;
    private bool _altDown;
    private bool _checkMode;
    private bool _destroying;
    private bool _settingBounds;
    private DataItem? _copySource;

    /// <summary>選択を指示したがコンテナがまだできていないノード (TreeView.SelectedItem に反映されるまでの間)。</summary>
    private NodeViewModel? _pendingSelect;

    // 絞り込み
    private string _filter = "";

    public nint Hwnd { get; }

    internal PopupWindow(AppController app)
    {
        _app = app;
        InitializeComponent();
        Hwnd = new WindowInteropHelper(this).EnsureHandle();
        Tree.ItemsSource = _nodes;
        Tree.SelectedItemChanged += (_, _) => _pendingSelect = null;

        // Alt+Tab・タスクバーに出さない
        var ex = Native.GetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLongPtr(Hwnd, Native.GWL_EXSTYLE, (ex | Native.WS_EX_TOOLWINDOW) & ~(nint)Native.WS_EX_APPWINDOW);

        Closing += PopupWindow_Closing;
        Deactivated += PopupWindow_Deactivated;
        SizeChanged += PopupWindow_SizeChanged;
        TranslatePanel.BackRequested += TranslateBack;
        TranslatePanel.MaximizeRequested += ToggleTranslateMaximized;
        TranslatePanel.Decided += (text, copyOnly) => ClosePopup(true, text: text, textCopyOnly: copyOnly);

        ApplyVisual();
    }

    private Core.Settings.Charu4Settings Settings => _app.Settings;
    private DataTree DataTree => _app.Tree;

    private NodeViewModel? Selected => Tree.SelectedItem as NodeViewModel ?? _pendingSelect;

    // =====================================================================
    // 表示・非表示
    // =====================================================================

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint after, int x, int y, int cx, int cy, uint flags);

    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;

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

        _altDown = false;
        SetCheckMode(false);
        ResetFilter();
        EndTranslate();
        Rebuild(select);
        SetBounds(x, y, Math.Max(w, 120), Math.Max(h, 80));
        _visible = true;
        Log.Info($"Popup: 表示 前面={Native.GetClassName(Native.GetForegroundWindow())} SelectId={Settings.SelectId} 選択予定={select?.Id}");
        Show();
        Activate();
        FocusInfo.ForceForeground(Hwnd);
        Log.Info($"Popup: 表示後 前面が自分={Native.GetForegroundWindow() == Hwnd}");
        FocusSelected();
    }

    /// <summary>物理ピクセルで位置・サイズを設定。DPI の違うモニターへ移るときに WPF がサイズを換算し直すので、移動してからサイズを決める。</summary>
    private void SetBounds(int x, int y, int w, int h)
    {
        _settingBounds = true;
        try
        {
            SetWindowPos(Hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            SetWindowPos(Hwnd, 0, 0, 0, w, h, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
        }
        finally
        {
            _settingBounds = false;
        }
    }

    internal void CancelPopup()
    {
        ClosePopup(false);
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

    private void PopupWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (!_destroying)
        {
            e.Cancel = true;
            ClosePopup(false);
        }
    }

    /// <summary>ポップアップを閉じて結果を本体に渡す (旧 enterData / closePopup)。</summary>
    /// <param name="text">翻訳の一覧で決めた文字列 (ツリーの項目の代わりに貼り付ける)。</param>
    private void ClosePopup(bool ok, NodeViewModel? enter = null, string? text = null, bool textCopyOnly = false)
    {
        if (!_visible)
        {
            return;
        }
        _visible = false;
        HideToolTip();
        bool filtered = _filter.Length > 0;
        var selected = enter ?? Selected;
        var checkedItems = _checkMode
            ? VisibleOrAll(_nodes).Where(n => n.IsChecked && n.Item.IsData).Select(n => n.Item).ToList()
            : new List<DataItem>();
        if (selected is not null)
        {
            Settings.SelectId = selected.Item.Id;
        }
        Log.Info($"Popup: 閉じる ok={ok} 選択={selected?.Item.Id}");
        SetCheckMode(false);
        ResetFilter();
        EndTranslate();
        if (filtered)
        {
            Rebuild(selected?.Item); // 次回表示用にツリー表示に戻す
        }
        Hide();
        // Shift は Enter / ダブルクリックを処理している今の状態で見る。閉じた後 (OnPopupClosed) に
        // GetAsyncKeyState で見ると、Shift を素早く離したときに「コピーのみ」にならず貼り付けてしまう
        bool copyOnly = ok && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var result = text is not null
            ? new PopupResult(ok, null, Array.Empty<DataItem>(), textCopyOnly, text)
            : new PopupResult(ok, ok ? selected?.Item : null, ok ? checkedItems : Array.Empty<DataItem>(), copyOnly);
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _app.OnPopupClosed(result));
    }

    private void PopupWindow_Deactivated(object? sender, EventArgs e)
    {
        Log.Info($"Popup: Deactivated visible={_visible} alt={Native.IsKeyDown(Native.VK_MENU)}");
        if (!_visible || _modal || _menuOpen)
        {
            return;
        }
        // 表示直後に、前面のまま Deactivated が来ることがある (HK-01: 一瞬出て消える)。
        // 少し後に本当に前面が他のウィンドウへ移っているときだけ閉じる
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (!_visible || _modal || _menuOpen)
            {
                return;
            }
            var fg = Native.GetForegroundWindow();
            if (fg == Hwnd)
            {
                Log.Info("Popup: Deactivated だが前面のままなので閉じない");
                return;
            }
            Log.Info($"Popup: 非アクティブになったので閉じる (前面のクラス: {Native.GetClassName(fg)})");
            ClosePopup(false);
        });
    }

    private void PopupWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // 翻訳の一覧の間は広げた大きさなので、設定に保存しない
        if (!_visible || _settingBounds || _translating || !GetWindowRect(Hwnd, out var r))
        {
            return;
        }
        double scale = ScaleAt(r.Left, r.Top);
        Settings.PopupWidth = (int)((r.Right - r.Left) / scale);
        Settings.PopupHeight = (int)((r.Bottom - r.Top) / scale);
    }

    // =====================================================================
    // ツリー構築
    // =====================================================================

    private void Rebuild(DataItem? select)
    {
        HideToolTip();
        _map.Clear();
        _nodes.Clear();
        _pendingSelect = null;
        bool filtering = _filter.Length > 0;
        var items = filtering ? DataTree.Filter(_filter) : DataTree.Roots.ToList();
        foreach (var it in items)
        {
            _nodes.Add(Build(it, null));
        }
        // 絞り込み中は平らな一覧なので並べ替え・D&D は無効
        Tree.AllowDrop = !filtering;
        FilterEmpty.Visibility = filtering && _nodes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (select is not null && _map.TryGetValue(select, out var vm))
        {
            SetSelected(vm);
        }
        else if (_nodes.Count > 0)
        {
            SetSelected(_nodes[0]);
        }
    }

    private NodeViewModel Build(DataItem item, NodeViewModel? parent)
    {
        var vm = new NodeViewModel(item, parent, _visual) { CheckMode = _checkMode };
        _map[item] = vm;
        foreach (var c in item.Children)
        {
            vm.Children.Add(Build(c, vm));
        }
        return vm;
    }

    /// <summary>選択だけを変える (フォーカスは動かさない)。WPF の TreeView は SelectedItem を設定できないのでノードの IsSelected で選ぶ。</summary>
    private void SetSelected(NodeViewModel vm)
    {
        var old = Selected;
        if (old is not null && !ReferenceEquals(old, vm))
        {
            old.IsSelected = false;
        }
        _pendingSelect = vm;
        vm.IsSelected = true;
        if (ReferenceEquals(Tree.SelectedItem, vm))
        {
            _pendingSelect = null;
        }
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
        SetSelected(vm);
        FocusSelected();
    }

    private void Select(DataItem? item)
    {
        if (item is not null && _map.TryGetValue(item, out var vm))
        {
            Select(vm);
        }
    }

    /// <summary>ノードのコンテナ (TreeViewItem)。親から順にたどる。まだできていなければ null。</summary>
    private TreeViewItem? ContainerOf(NodeViewModel? vm)
    {
        if (vm is null)
        {
            return null;
        }
        var path = new Stack<NodeViewModel>();
        for (var p = vm; p is not null; p = p.Parent)
        {
            path.Push(p);
        }
        ItemsControl parent = Tree;
        TreeViewItem? tvi = null;
        foreach (var n in path)
        {
            tvi = parent.ItemContainerGenerator.ContainerFromItem(n) as TreeViewItem;
            if (tvi is null)
            {
                return null;
            }
            parent = tvi;
        }
        return tvi;
    }

    /// <summary>項目の 1 行分 (子を含まない見出し部分) の要素。</summary>
    private static FrameworkElement HeaderOf(TreeViewItem tvi)
    {
        return tvi.Template?.FindName("PART_Header", tvi) as FrameworkElement ?? tvi;
    }

    private void FocusSelected()
    {
        FocusSelected(0);
    }

    /// <summary>
    /// 選択項目にキーボードフォーカスを移す。フォルダの中の項目は、表示直後や展開直後にはまだコンテナが
    /// できていないことがあるので、レイアウトを更新して何回か取り直す (POP-07)。
    /// </summary>
    private void FocusSelected(int attempt)
    {
        const int MaxAttempts = 10;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var vm = Selected;
            if (vm is null || !_visible)
            {
                Tree.Focus();
                return;
            }
            var tvi = ContainerOf(vm);
            if (tvi is null)
            {
                Tree.UpdateLayout();
                tvi = ContainerOf(vm);
            }
            if (tvi is not null)
            {
                tvi.BringIntoView();
                tvi.Focus();
                if (attempt > 0)
                {
                    Log.Info($"Popup: FocusSelected {attempt + 1} 回目で項目へ");
                }
                return;
            }
            if (attempt + 1 < MaxAttempts)
            {
                FocusSelected(attempt + 1);
                return;
            }
            Log.Info($"Popup: FocusSelected コンテナが見つからない id={vm.Item.Id}");
            Tree.Focus();
        });
    }

    /// <summary>展開状態に従った表示順のノード。</summary>
    private static IEnumerable<NodeViewModel> VisibleNodes(IEnumerable<NodeViewModel> nodes)
    {
        foreach (var n in nodes)
        {
            yield return n;
            if (n.IsExpanded)
            {
                foreach (var c in VisibleNodes(n.Children))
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

    /// <summary>イベントの発生元を含む項目のコンテナ。</summary>
    private static TreeViewItem? ItemFromSource(object? source)
    {
        for (var d = source as DependencyObject; d is not null; d = ParentOf(d))
        {
            if (d is TreeViewItem tvi)
            {
                return tvi;
            }
            if (d is TreeView)
            {
                return null;
            }
        }
        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject d)
    {
        return d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
    }

    /// <summary>発生元が展開ボタン (▶) の中か。</summary>
    private static bool IsInToggleButton(object? source)
    {
        for (var d = source as DependencyObject; d is not null and not TreeViewItem; d = ParentOf(d))
        {
            if (d is ToggleButton)
            {
                return true;
            }
        }
        return false;
    }

    // =====================================================================
    // 決定・チェック
    // =====================================================================

    private void Enter(NodeViewModel vm)
    {
        if (vm.Item.IsData || (_checkMode && vm.IsChecked))
        {
            ClosePopup(true, vm);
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

    private void Tree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || IsInToggleButton(e.OriginalSource))
        {
            return;
        }
        if (ItemFromSource(e.OriginalSource)?.DataContext is NodeViewModel vm && vm.Item.IsData)
        {
            e.Handled = true;
            ClosePopup(true, vm);
        }
    }

    // =====================================================================
    // ツールチップ
    // Charu3 と同じく、マウスを乗せて ToolTipDelay ms 経ったときだけ開く
    // (ToolTipService はキーボードでフォーカスが移っただけでも開くため使わない)
    // =====================================================================

    private DispatcherTimer? _tipTimer;
    private FrameworkElement? _tipTarget;
    private ToolTip? _tip;

    private void Item_MouseEnter(object sender, MouseEventArgs e)
    {
        HideToolTip();
        if (sender is not FrameworkElement fe || _modal || _menuOpen || _dragging)
        {
            return;
        }
        _tipTarget = fe;
        _tipTimer ??= CreateTipTimer();
        _tipTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(Settings.ToolTipDelay, 0));
        _tipTimer.Start();
    }

    private void Item_MouseLeave(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(sender, _tipTarget))
        {
            HideToolTip();
        }
    }

    private DispatcherTimer CreateTipTimer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!_visible || _modal || _menuOpen || _tipTarget?.DataContext is not NodeViewModel vm || vm.ToolTip is not { } content)
            {
                return;
            }
            _tip = new ToolTip
            {
                Content = content is string s ? new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, MaxWidth = 600 } : content,
                PlacementTarget = _tipTarget,
                Placement = PlacementMode.Mouse,
            };
            _tip.IsOpen = true;
        };
        return timer;
    }

    private void HideToolTip()
    {
        _tipTimer?.Stop();
        if (_tip is not null)
        {
            _tip.IsOpen = false;
            _tip = null;
        }
        _tipTarget = null;
    }

    /// <summary>アイコンをクリックしたらワンタイム項目をロック (旧 OnClickMyTree)。</summary>
    private void Icon_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NodeViewModel vm && vm.Item.IsOneTime)
        {
            DataTree.SetKind(vm.Item, DataKind.Lock);
            vm.Refresh();
            _app.NotifyTreeEdited();
        }
    }

    // =====================================================================
    // キー操作
    // =====================================================================

    internal static Key RealKey(KeyEventArgs e)
    {
        return e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key,
        };
    }

    private void Tree_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_modal || !_visible)
        {
            return;
        }
        HideToolTip();
        var key = RealKey(e);
        _altDown = key is Key.LeftAlt or Key.RightAlt;
        if (TryStartTranslate(key))
        {
            e.Handled = true;
            return;
        }
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var cur = Selected;
        var visible = VisibleNodes(_nodes).ToList();
        int idx = cur is null ? -1 : visible.IndexOf(cur);

        switch (key)
        {
            case Key.Escape:
                e.Handled = true;
                if (_filter.Length > 0)
                {
                    EndFilter();
                }
                else
                {
                    ClosePopup(false);
                }
                return;
            case Key.Enter:
                e.Handled = true;
                if (cur is not null)
                {
                    Enter(cur);
                }
                return;
            case Key.Space:
                e.Handled = true;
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
            case Key.Tab:
                e.Handled = true;
                ToggleCheck(cur);
                return;
            case Key.Delete:
                e.Handled = true;
                DeleteSelected();
                return;
            case Key.Z when ctrl:
                e.Handled = true;
                UndoDelete();
                return;
            case Key.F1:
                e.Handled = true;
                ShowInfo(cur);
                return;
            case Key.F2:
                e.Handled = true;
                Rename(cur);
                return;
            case Key.Apps:
                // 離したときに開く (Tree_PreviewKeyUp)。押したときに開くと、離したときに Windows が送る
                // WM_CONTEXTMENU で開いたメニューがすぐ閉じる
                e.Handled = true;
                return;
            case Key.F10 when shift:
                e.Handled = true;
                ShowMenu(cur, false);
                return;
            case Key.Up:
            case Key.Down:
                if (shift && cur is not null)
                {
                    // Shift+↑↓: 次の (子を持つ) フォルダへ
                    e.Handled = true;
                    int step = key == Key.Down ? 1 : -1;
                    for (int i = idx + step; i >= 0 && i < visible.Count; i += step)
                    {
                        if (visible[i].Children.Count > 0)
                        {
                            Select(visible[i]);
                            break;
                        }
                    }
                }
                return;
            case Key.Left:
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

    private void Tree_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        // Alt 単独押しでメニュー (旧 WM_SYSKEYUP)
        var key = RealKey(e);
        if (key == Key.Apps)
        {
            // Handled にして DefWindowProc に渡さない (WM_CONTEXTMENU を出させない)
            e.Handled = true;
            if (_visible && !_modal)
            {
                ShowMenu(Selected, false);
            }
            return;
        }
        if (key is Key.LeftAlt or Key.RightAlt)
        {
            e.Handled = true; // 既定のメニュー操作 (SC_KEYMENU) をさせない
            if (_altDown && _visible && !_modal)
            {
                _altDown = false;
                ShowMenu(Selected, false);
            }
        }
    }

    /// <summary>文字を入力したら絞り込みを始める (I8)。</summary>
    private void Tree_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var text = e.Text;
        if (_modal || !_visible || text.Length == 0 || text.Any(char.IsControl) || text == " "
            || Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            return;
        }
        e.Handled = true;
        StartFilter(text);
    }

    // =====================================================================
    // 絞り込み (I8)
    // =====================================================================

    /// <summary>文字入力で絞り込みを開始。以降の入力は FilterBox (IME 可) が受ける。</summary>
    private void StartFilter(string first)
    {
        FilterPanel.Visibility = Visibility.Visible;
        FilterBox.Text += first;
        FilterBox.SelectionStart = FilterBox.Text.Length;
        FilterBox.Focus();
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
        FilterPanel.Visibility = Visibility.Collapsed;
        FilterEmpty.Visibility = Visibility.Collapsed;
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var text = FilterBox.Text;
        FilterPlaceholder.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_visible)
        {
            return;
        }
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

    private void FilterBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_modal || !_visible)
        {
            return;
        }
        if (TryStartTranslate(RealKey(e)))
        {
            e.Handled = true;
            return;
        }
        int idx = Selected is { } cur ? _nodes.IndexOf(cur) : -1;
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                EndFilter();
                return;
            case Key.Enter:
                e.Handled = true;
                if (Selected is { } vm)
                {
                    Enter(vm);
                }
                return;
            case Key.Down:
            case Key.Up:
                e.Handled = true;
                if (_nodes.Count > 0)
                {
                    int next = e.Key == Key.Down ? Math.Min(idx + 1, _nodes.Count - 1) : Math.Max(idx - 1, 0);
                    SetSelected(_nodes[next]);
                    ContainerOf(_nodes[next])?.BringIntoView();
                }
                return;
            case Key.Tab:
                e.Handled = true;
                ToggleCheck(Selected);
                return;
        }
    }

    // =====================================================================
    // 翻訳の一覧
    // =====================================================================

    /// <summary>翻訳の一覧の最小の大きさ (96dpi 基準)。</summary>
    private const int TranslateWidth = 640, TranslateHeight = 400;

    private bool _translating;
    private RECT _treeBounds;

    /// <summary>翻訳の一覧を最大化しているか。終了するまで覚えておき、次に開くときも同じにする。</summary>
    private bool _translateMaximized;

    /// <summary>最大化を解除したときの位置・大きさ。</summary>
    private RECT _translateBounds;

    internal static ModifierKeys ToModifierKeys(HotKeyModifiers m)
    {
        return (m.HasFlag(HotKeyModifiers.Alt) ? ModifierKeys.Alt : 0) | (m.HasFlag(HotKeyModifiers.Control) ? ModifierKeys.Control : 0)
            | (m.HasFlag(HotKeyModifiers.Shift) ? ModifierKeys.Shift : 0) | (m.HasFlag(HotKeyModifiers.Win) ? ModifierKeys.Windows : 0);
    }

    /// <summary>ポップアップキーの修飾キー + 言語のキーなら、翻訳の一覧に切り替えて翻訳を始める。</summary>
    private bool TryStartTranslate(Key key)
    {
        var t = Settings.Translate;
        if (!t.Enabled)
        {
            return false;
        }
        var mod = TranslateSettings.ModifiersFor(Settings.Popup.PopupKeyMod);
        int lang = t.IndexOfKey(KeyInterop.VirtualKeyFromKey(key));
        if (lang < 0 || Keyboard.Modifiers != ToModifierKeys(mod))
        {
            return false;
        }
        if (_translating)
        {
            return true; // キーリピート
        }
        HideToolTip();
        GetWindowRect(Hwnd, out _treeBounds);
        _translating = true;
        Tree.Visibility = Visibility.Collapsed;
        FilterPanel.Visibility = Visibility.Collapsed;
        FilterEmpty.Visibility = Visibility.Collapsed;
        TranslatePanel.Visibility = Visibility.Visible;

        double scale = ScaleAt(_treeBounds.Left, _treeBounds.Top);
        int w = Math.Max(_treeBounds.Right - _treeBounds.Left, (int)(TranslateWidth * scale));
        int h = Math.Max(_treeBounds.Bottom - _treeBounds.Top, (int)(TranslateHeight * scale));
        var (x, y) = ScreenHelper.Revise(_treeBounds.Left, _treeBounds.Top, w, h);
        _translateBounds = new RECT { Left = x, Top = y, Right = x + w, Bottom = y + h };
        ApplyTranslateBounds();

        var session = _app.GetTranslation(out var message);
        TranslatePanel.Begin(session, message, t, mod, lang, _visual);
        _ = session?.StartAsync();
        return true;
    }

    /// <summary>翻訳の一覧の最大化と元の大きさを切り替える。</summary>
    private void ToggleTranslateMaximized()
    {
        if (!_translating)
        {
            return;
        }
        if (!_translateMaximized)
        {
            GetWindowRect(Hwnd, out _translateBounds); // 枠のドラッグで変えた大きさに戻せるようにする
        }
        _translateMaximized = !_translateMaximized;
        ApplyTranslateBounds();
    }

    /// <summary>WindowState.Maximized はタイトルバーのないウィンドウではタスクバーまで覆うので、作業領域の大きさにする。</summary>
    private void ApplyTranslateBounds()
    {
        var b = _translateBounds;
        if (_translateMaximized)
        {
            var area = ScreenHelper.WorkAreaAt(b.Left, b.Top);
            SetBounds(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
        }
        else
        {
            SetBounds(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top);
        }
        TranslatePanel.ShowMaximized(_translateMaximized);
    }

    /// <summary>Esc: 翻訳中なら中止し、ツリー (絞り込み中ならその結果) に戻る。</summary>
    private void TranslateBack()
    {
        _app.CancelTranslation();
        var b = _treeBounds;
        SetBounds(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top);
        EndTranslate();
        if (_filter.Length > 0)
        {
            FilterPanel.Visibility = Visibility.Visible;
            FilterEmpty.Visibility = _nodes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            FilterBox.Focus();
        }
        else
        {
            FocusSelected();
        }
    }

    /// <summary>ツリーの表示に戻す (大きさは変えない)。</summary>
    private void EndTranslate()
    {
        if (!_translating)
        {
            return;
        }
        _translating = false;
        TranslatePanel.End();
        TranslatePanel.Visibility = Visibility.Collapsed;
        Tree.Visibility = Visibility.Visible;
    }

    // =====================================================================
    // ドラッグ＆ドロップ (WPF の TreeView には並べ替えの機能がないので自前で行う)
    // =====================================================================

    private const string DragFormat = "Charu4.NodeViewModel";
    private Point _dragStart;
    private NodeViewModel? _dragCandidate;
    private bool _dragging;
    private NodeViewModel? _dropTarget;
    private ScrollViewer? _scroll;

    private void Tree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = null;
        if (_filter.Length > 0 || IsInToggleButton(e.OriginalSource) || e.OriginalSource is DependencyObject d && FindAncestor<CheckBox>(d) is not null)
        {
            return;
        }
        if (ItemFromSource(e.OriginalSource)?.DataContext is NodeViewModel vm)
        {
            _dragCandidate = vm;
            _dragStart = e.GetPosition(Tree);
        }
    }

    private void Tree_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragCandidate is null || _dragging || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }
        var pos = e.GetPosition(Tree);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }
        var vm = _dragCandidate;
        _dragCandidate = null;
        HideToolTip();
        _dragging = true;
        try
        {
            DragDrop.DoDragDrop(Tree, new DataObject(DragFormat, vm), DragDropEffects.Move);
        }
        finally
        {
            _dragging = false;
            ClearDropHint();
        }
    }

    private static T? FindAncestor<T>(DependencyObject d) where T : DependencyObject
    {
        for (var p = d; p is not null; p = ParentOf(p))
        {
            if (p is T t)
            {
                return t;
            }
        }
        return null;
    }

    /// <summary>ドロップ先とその位置。移動できないときは null。</summary>
    private (NodeViewModel Target, DropHint Hint)? DropPosition(DragEventArgs e)
    {
        if (e.Data.GetData(DragFormat) is not NodeViewModel dragged)
        {
            return null;
        }
        var tvi = ItemFromSource(e.OriginalSource);
        if (tvi?.DataContext is not NodeViewModel target || DataTree.IsAncestorOrSelf(dragged.Item, target.Item))
        {
            return null;
        }
        var header = HeaderOf(tvi);
        double y = e.GetPosition(header).Y, h = Math.Max(header.ActualHeight, 1);
        DropHint hint;
        if (target.Item.IsFolder)
        {
            hint = y < h * 0.25 ? DropHint.Before : y > h * 0.75 && !target.IsExpanded ? DropHint.After : DropHint.Into;
        }
        else
        {
            hint = y < h / 2 ? DropHint.Before : DropHint.After;
        }
        return (target, hint);
    }

    private void Tree_DragOver(object sender, DragEventArgs e)
    {
        var drop = DropPosition(e);
        ClearDropHint();
        if (drop is { } d)
        {
            d.Target.DropHint = d.Hint;
            _dropTarget = d.Target;
            e.Effects = DragDropEffects.Move;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
        AutoScroll(e);
    }

    /// <summary>ドラッグ中に上端・下端に近づいたらスクロール。</summary>
    private void AutoScroll(DragEventArgs e)
    {
        _scroll ??= FindDescendant<ScrollViewer>(Tree);
        if (_scroll is null)
        {
            return;
        }
        double y = e.GetPosition(Tree).Y;
        const double Edge = 16;
        if (y < Edge)
        {
            _scroll.LineUp();
        }
        else if (y > Tree.ActualHeight - Edge)
        {
            _scroll.LineDown();
        }
    }

    private static T? FindDescendant<T>(DependencyObject d) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if (c is T t)
            {
                return t;
            }
            if (FindDescendant<T>(c) is { } r)
            {
                return r;
            }
        }
        return null;
    }

    private void Tree_DragLeave(object sender, DragEventArgs e)
    {
        ClearDropHint();
    }

    private void ClearDropHint()
    {
        if (_dropTarget is not null)
        {
            _dropTarget.DropHint = DropHint.None;
            _dropTarget = null;
        }
    }

    private void Tree_Drop(object sender, DragEventArgs e)
    {
        var drop = DropPosition(e);
        ClearDropHint();
        e.Handled = true;
        if (drop is not { } d || e.Data.GetData(DragFormat) is not NodeViewModel dragged)
        {
            return;
        }
        var target = d.Target.Item;
        bool moved;
        if (d.Hint == DropHint.Into)
        {
            moved = DataTree.MoveTo(dragged.Item, target, 0);
        }
        else
        {
            var siblings = target.Parent?.Children ?? DataTree.Roots;
            int index = siblings.IndexOf(target) + (d.Hint == DropHint.After ? 1 : 0);
            moved = DataTree.MoveTo(dragged.Item, target.Parent, index);
        }
        if (moved)
        {
            if (d.Hint == DropHint.Into)
            {
                target.IsOpen = true;
            }
            AfterEdit(dragged.Item);
        }
    }

    // =====================================================================
    // メニュー (旧 IDR_LISTMENU)
    // =====================================================================

    private void Tree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        HideToolTip();
        if (ItemFromSource(e.OriginalSource) is { DataContext: NodeViewModel vm } tvi)
        {
            SetSelected(vm);
            tvi.Focus();
        }
    }

    private void Tree_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_modal)
        {
            return;
        }
        e.Handled = true;
        var vm = ItemFromSource(e.OriginalSource)?.DataContext as NodeViewModel;
        ShowMenu(vm, true);
    }

    private void ShowMenu(NodeViewModel? vm, bool atMouse)
    {
        HideToolTip();
        var item = vm?.Item;
        var menu = new ContextMenu();
        MenuItem Add(ItemCollection items, string text, Action action, bool enabled = true, string? accel = null)
        {
            var mi = new MenuItem { Header = text, IsEnabled = enabled };
            if (accel is not null)
            {
                mi.InputGestureText = accel;
            }
            mi.Click += (_, _) => action();
            items.Add(mi);
            return mi;
        }

        var icon = new MenuItem { Header = "アイコンを変更(_I)", IsEnabled = item?.IsData == true };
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

        var sub = new MenuItem { Header = "項目処理(_S)" };
        Add(sub.Items, "ロックする(_L)", () => ChangeKind(vm, DataKind.Lock), item?.IsOneTime == true);
        Add(sub.Items, "ワンタイム項目にする(_N)", () => ChangeKind(vm, DataKind.OneTime), item?.IsLock == true);
        sub.Items.Add(new Separator());
        Add(sub.Items, "インポート(_I)...", () => Import(vm));
        Add(sub.Items, "エクスポート(_X)...", () => RunModal(() => _app.ExportItem(item!)), item is not null);
        menu.Items.Add(sub);

        Add(menu.Items, _checkMode ? "複数ペーストを解除(_H)" : "複数ペースト(_H)", () =>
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
        menu.Items.Add(new Separator());
        Add(menu.Items, "データを追加(_A)...", () => AddData(vm));
        Add(menu.Items, "新規フォルダを作る(_N)", () => NewFolder(vm));
        Add(menu.Items, "データをコピー(_C)", () => _copySource = item, item is not null);
        Add(menu.Items, "データを貼り付け(_P)", () => PasteCopy(vm), _copySource is not null);
        menu.Items.Add(new Separator());
        Add(menu.Items, "削除(_D)", DeleteSelected, item is not null, "Del");
        Add(menu.Items, "フォルダの内容をクリア(_F)", () => ClearFolder(vm), item?.IsFolder == true);
        Add(menu.Items, "削除を元に戻す(_U)", UndoDelete, DataTree.CanUndo, "Ctrl+Z");
        Add(menu.Items, "名前の変更(_M)", () => RunAfterMenu(() => Rename(vm)), item is not null, "F2");
        menu.Items.Add(new Separator());
        Add(menu.Items, "設定(_O)...", OpenSettings);
        Add(menu.Items, "プロパティ(_R)...", () => EditData(vm), item is not null);

        _menuOpen = true;
        _contextMenuOpen = true;
        _afterMenu = null;
        Log.Info($"Popup: メニュー表示 マウス位置={atMouse}");
        menu.Closed += (_, _) =>
        {
            Log.Info("Popup: メニューを閉じた");
            _menuOpen = false;
            _contextMenuOpen = false;
            if (_visible && !_modal)
            {
                FocusSelected();
            }
            if (_afterMenu is { } action)
            {
                _afterMenu = null;
                RunAfterMenu(action);
            }
        };
        if (atMouse)
        {
            menu.PlacementTarget = Tree;
            menu.Placement = PlacementMode.MousePoint;
        }
        else if (ContainerOf(vm) is { } tvi)
        {
            menu.PlacementTarget = HeaderOf(tvi);
            menu.Placement = PlacementMode.Bottom;
            menu.HorizontalOffset = 8;
        }
        else
        {
            menu.PlacementTarget = Tree;
            menu.Placement = PlacementMode.Relative;
            menu.HorizontalOffset = 8;
            menu.VerticalOffset = 8;
        }
        menu.IsOpen = true;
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
            RunAfterMenu(() => Rename(nvm));
        }
    }

    /// <summary>
    /// 右クリックメニューが閉じきって、フォーカスがツリーに戻った後に実行する。メニューの Closed は項目の Click より
    /// 後に来ることがあり、先に入力欄を開くと、閉じたときの FocusSelected にフォーカスを奪われて絞り込みになる (MENU-08)。
    /// </summary>
    private void RunAfterMenu(Action action)
    {
        if (_contextMenuOpen)
        {
            _afterMenu = action;
            return;
        }
        // FocusSelected (Loaded) より後
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_visible)
            {
                action();
            }
        });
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
        var visible = VisibleNodes(_nodes).ToList();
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

    /// <summary>項目の下に出す小さなポップアップ (名前の変更・内容表示)。閉じたらツリーにフォーカスを戻す。</summary>
    private Popup ShowFlyout(TreeViewItem tvi, UIElement content, PlacementMode placement, Action? closed = null)
    {
        var border = new Border
        {
            Child = content,
            Padding = new Thickness(6),
            BorderThickness = new Thickness(1),
        };
        border.SetResourceReference(Border.BackgroundProperty, SystemColors.WindowBrushKey);
        border.SetResourceReference(Border.BorderBrushProperty, SystemColors.ActiveBorderBrushKey);
        var popup = new Popup
        {
            Child = border,
            PlacementTarget = HeaderOf(tvi),
            Placement = placement,
            StaysOpen = false,
            AllowsTransparency = false,
        };
        border.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                popup.IsOpen = false;
            }
        };
        _menuOpen = true;
        popup.Closed += (_, _) =>
        {
            _menuOpen = false;
            closed?.Invoke();
            FocusSelected();
        };
        popup.IsOpen = true;
        return popup;
    }

    /// <summary>F2: 名前の変更 (インライン)。</summary>
    private void Rename(NodeViewModel? vm)
    {
        if (vm is null || ContainerOf(vm) is not { } tvi)
        {
            return;
        }
        var box = new TextBox { Text = vm.Item.Title, MinWidth = 180, AcceptsReturn = false };
        bool commit = false;
        Popup? popup = null;
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                commit = true;
                e.Handled = true;
                popup!.IsOpen = false;
            }
        };
        popup = ShowFlyout(tvi, box, PlacementMode.Bottom, () =>
        {
            if (commit && box.Text.Length > 0 && box.Text != vm.Item.Title)
            {
                DataTree.Edit(vm.Item, i => i.Title = box.Text);
                vm.Refresh();
                _app.NotifyTreeEdited();
            }
        });
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            box.Focus();
            box.SelectAll();
        });
    }

    /// <summary>F1: 内容表示。</summary>
    private void ShowInfo(NodeViewModel? vm)
    {
        if (vm is null || ContainerOf(vm) is not { } tvi || vm.ToolTip is not string text)
        {
            return;
        }
        var box = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 480,
            MaxHeight = 400,
            BorderThickness = new Thickness(0),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        ShowFlyout(tvi, box, PlacementMode.Right);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => box.Focus());
    }
}
