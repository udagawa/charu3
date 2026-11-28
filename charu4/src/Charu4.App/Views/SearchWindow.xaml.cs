using Charu4.Core.Data;
using Charu4.Interop;
using Microsoft.UI.Xaml;
using VirtualKey = Windows.System.VirtualKey;

namespace Charu4.Views;

/// <summary>検索ダイアログ (旧 CSerchDialog)。</summary>
public sealed partial class SearchWindow : Window
{
    private readonly AppController _app;
    private readonly DataItem? _start;
    private readonly Action<DataItem?> _done;
    private bool _finished;

    internal SearchWindow(AppController app, DataItem? start, Action<DataItem?> done)
    {
        _app = app;
        _start = start;
        _done = done;
        InitializeComponent();
        KindRadios.SelectedIndex = Math.Clamp(app.Settings.SearchKind, 0, 2);
        LogicRadios.SelectedIndex = Math.Clamp(app.Settings.SearchLogic, 0, 1);
        KeyBox.Text = app.Settings.SearchKey;
        Closed += (_, _) => Finish(null);
        Root.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OkButton_Click(this, new RoutedEventArgs());
            }
            else if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
        WindowHelper.ShowDialog(this, "検索", 420, 330);
        KeyBox.Focus(FocusState.Programmatic);
        KeyBox.SelectAll();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var s = _app.Settings;
        s.SearchKind = Math.Max(KindRadios.SelectedIndex, 0);
        s.SearchLogic = Math.Max(LogicRadios.SelectedIndex, 0);
        s.SearchKey = KeyBox.Text;
        s.SaveEnv();
        var found = _app.Tree.Search((SearchKind)s.SearchKind, (SearchLogic)s.SearchLogic, s.SearchKey, _start);
        if (found is null)
        {
            Win32Dialogs.Show($"「{s.SearchKey}」は見つかりませんでした。", Win32Dialogs.MB_ICONINFORMATION, WindowHelper.Hwnd(this));
            return;
        }
        Finish(found);
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Finish(DataItem? result)
    {
        if (!_finished)
        {
            _finished = true;
            _done(result);
        }
    }
}
