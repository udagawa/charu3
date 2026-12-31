using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Charu4.Core.Settings;
using Charu4.Core.Translation;

namespace Charu4.Views;

/// <summary>翻訳の一覧の 1 行の表示。</summary>
public sealed class TranslateRowViewModel : INotifyPropertyChanged
{
    private const int MaxLine = 300;

    internal TranslateRowViewModel(TranslationRow row, PopupVisual visual)
    {
        Row = row;
        Visual = visual;
        SourceLine = OneLine(row.Source);
    }

    internal TranslationRow Row { get; }
    public PopupVisual Visual { get; }
    public double SourceFontSize => Math.Max(Visual.FontSize * 0.85, 8);
    public string SourceLine { get; }
    public string ResultLine { get; private set; } = "";
    public double ResultOpacity { get; private set; } = 1;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>language 番目の言語の訳。まだなければ null。</summary>
    internal string? Translation(int language)
    {
        return Row.State == TranslationState.Done && language < Row.Translations.Count ? Row.Translations[language] : null;
    }

    /// <summary>訳、または訳がない理由。</summary>
    internal string ResultText(int language)
    {
        return Row.State switch
        {
            TranslationState.Done => Translation(language) ?? "",
            TranslationState.Running => "翻訳中…",
            TranslationState.Skipped => "長いため未翻訳 (Enter で翻訳)",
            TranslationState.Failed => $"{Row.Error} (F5 でやり直し)",
            _ => Row.Error,
        };
    }

    internal void Refresh(int language)
    {
        ResultLine = OneLine(ResultText(language));
        ResultOpacity = Row.State == TranslationState.Done ? 1 : 0.6;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private static string OneLine(string s)
    {
        var head = s.Length > MaxLine ? s[..MaxLine] : s;
        return string.Join(' ', head.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}

/// <summary>ポップアップの中に出す翻訳の一覧。原文と訳を並べ、選んだ行を貼り付ける。</summary>
public sealed partial class TranslateView : UserControl
{
    /// <summary>最大化中の一覧の高さの上限。行がこれより多ければスクロールする。</summary>
    private const double MaximizedListHeight = 300;

    private TranslationSession? _session;
    private TranslateSettings _settings = new();
    private HotKeyModifiers _modifiers;
    private int _language;

    /// <summary>訳が届いたら決定する行 (訳を待つ間に Enter を押した)。</summary>
    private (TranslateRowViewModel Row, bool CopyOnly)? _waiting;

    /// <summary>決定した (文字列, コピーのみか)。</summary>
    internal event Action<string, bool>? Decided;

    /// <summary>Esc でツリーに戻る。</summary>
    internal event Action? BackRequested;

    /// <summary>最大化と元の大きさを切り替える (ウィンドウの大きさは PopupWindow が変える)。</summary>
    internal event Action? MaximizeRequested;

    public TranslateView()
    {
        InitializeComponent();
    }

    private TranslateRowViewModel? Selected => List.SelectedItem as TranslateRowViewModel;

    /// <summary>一覧を出す。session が null なら message だけを出す。</summary>
    internal void Begin(TranslationSession? session, string message, TranslateSettings settings, HotKeyModifiers modifiers, int language, PopupVisual visual)
    {
        End();
        _session = session;
        _settings = settings;
        _modifiers = modifiers;
        Foreground = visual.Text;
        FontFamily = visual.Font;
        SourceText.FontSize = ResultText.FontSize = visual.FontSize;
        DetailBorder.BorderBrush = visual.Border;

        LanguagePanel.Children.Clear();
        for (int i = 0; i < settings.Languages.Count; i++)
        {
            int index = i;
            var l = settings.Languages[i];
            var b = new ToggleButton { Content = $"{l.Name} ({l.Key})", Focusable = false, Margin = new Thickness(0, 0, 6, 2), Padding = new Thickness(10, 3, 10, 3) };
            b.Click += (_, _) => SetLanguage(index);
            LanguagePanel.Children.Add(b);
        }

        EmptyText.Text = message;
        EmptyText.Visibility = session is null ? Visibility.Visible : Visibility.Collapsed;
        DetailBorder.Visibility = List.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        if (session is not null)
        {
            List.ItemsSource = session.Rows.Select(r => new TranslateRowViewModel(r, visual)).ToList();
            List.SelectedIndex = 0;
            session.Changed += Session_Changed;
        }
        SetLanguage(language);
        FocusList();
    }

    /// <summary>一覧を閉じる。翻訳は止めない (届いた訳はメモリに残る)。</summary>
    internal void End()
    {
        if (_session is not null)
        {
            _session.Changed -= Session_Changed;
            _session = null;
        }
        _waiting = null;
        List.ItemsSource = null;
    }

    /// <summary>最大化の状態に表示を合わせる。最大化中は、一覧は行の分だけの高さにして全文を広く見せる。</summary>
    internal void ShowMaximized(bool maximized)
    {
        ListRow.Height = maximized ? GridLength.Auto : new GridLength(3, GridUnitType.Star);
        DetailRow.Height = new GridLength(maximized ? 1 : 2, GridUnitType.Star);
        List.MaxHeight = maximized ? MaximizedListHeight : double.PositiveInfinity;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922"; // ChromeRestore / ChromeMaximize
        var name = maximized ? "元のサイズに戻す" : "最大化";
        AutomationProperties.SetName(MaximizeButton, name);
        MaximizeButton.ToolTip = $"{name} (F11)";
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        MaximizeRequested?.Invoke();
    }

    internal void FocusList()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!IsVisible)
            {
                return;
            }
            List.UpdateLayout();
            if (List.ItemContainerGenerator.ContainerFromItem(List.SelectedItem) is ListBoxItem item)
            {
                item.Focus();
            }
            else
            {
                Focus();
            }
        });
    }

    internal void SetLanguage(int index)
    {
        _waiting = null;
        _language = index;
        for (int i = 0; i < LanguagePanel.Children.Count; i++)
        {
            ((ToggleButton)LanguagePanel.Children[i]).IsChecked = i == index;
        }
        Refresh();
    }

    private void Refresh()
    {
        foreach (var r in List.Items.OfType<TranslateRowViewModel>())
        {
            r.Refresh(_language);
        }
        ShowDetail();
        StatusText.Text = _waiting is { } w ? (w.CopyOnly ? "届きしだいコピーします" : "届きしだい貼り付けます")
            : _session is null ? ""
            : _session.IsRunning ? "翻訳中…"
            : $"直近 {_session.Rows.Count} 件";
    }

    private void ShowDetail()
    {
        ResultHeader.Text = _language < _settings.Languages.Count ? $"訳 ({_settings.Languages[_language].Name})" : "訳";
        SourceText.Text = Selected?.Row.Source ?? "";
        ResultText.Text = Selected?.ResultText(_language) ?? "";
    }

    private void Session_Changed()
    {
        if (_waiting is { } w && w.Row.Row.State != TranslationState.Running)
        {
            _waiting = null;
            if (w.Row.Translation(_language) is { } text)
            {
                Decided?.Invoke(text, w.CopyOnly);
                return;
            }
        }
        Refresh();
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _waiting = null; // 別の行に移ったら、待っていた貼り付けはやめる
        if (_session is not null)
        {
            Refresh();
        }
    }

    private void List_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.OriginalSource is DependencyObject d
            && ItemsControl.ContainerFromElement(List, d) is ListBoxItem)
        {
            e.Handled = true;
            Decide(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        }
    }

    /// <summary>選んだ行の訳に決める。翻訳中なら届くまで待ち、自動で送らなかった行なら翻訳を始める。</summary>
    private void Decide(bool copyOnly)
    {
        if (Selected is not { } row || _session is null)
        {
            return;
        }
        if (row.Translation(_language) is { } text)
        {
            Decided?.Invoke(text, copyOnly);
        }
        else if (row.Row.State == TranslationState.Running)
        {
            _waiting = (row, copyOnly);
            Refresh();
        }
        else if (row.Row.State == TranslationState.Skipped)
        {
            _ = _session.TranslateRowAsync(row.Row);
        }
    }

    private void View_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = PopupWindow.RealKey(e);
        var mods = Keyboard.Modifiers;
        int lang = _settings.IndexOfKey(KeyInterop.VirtualKeyFromKey(key));
        // 言語のキーは、そのままでも、開いたときの修飾キーを押したままでも効く
        if (lang >= 0 && (mods == ModifierKeys.None || mods == PopupWindow.ToModifierKeys(_modifiers)))
        {
            e.Handled = true;
            if (!e.IsRepeat)
            {
                SetLanguage(lang);
            }
            return;
        }
        switch (key)
        {
            case Key.Escape:
                e.Handled = true;
                BackRequested?.Invoke();
                return;
            case Key.Enter:
                e.Handled = true;
                if (e.IsRepeat)
                {
                    return;
                }
                if (mods == ModifierKeys.Control)
                {
                    if (Selected is { } row)
                    {
                        Decided?.Invoke(row.Row.Source, false);
                    }
                }
                else
                {
                    Decide(mods.HasFlag(ModifierKeys.Shift));
                }
                return;
            case Key.F5:
                e.Handled = true;
                if (!e.IsRepeat && Selected is { } r && _session is not null)
                {
                    _waiting = null;
                    _ = _session.TranslateRowAsync(r.Row);
                }
                return;
            case Key.F11:
                e.Handled = true;
                if (!e.IsRepeat)
                {
                    MaximizeRequested?.Invoke();
                }
                return;
            case Key.Tab:
                e.Handled = true; // 一覧の外へフォーカスを移さない
                return;
        }
    }

    private void View_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (PopupWindow.RealKey(e) is Key.LeftAlt or Key.RightAlt)
        {
            e.Handled = true; // 既定のメニュー操作 (SC_KEYMENU) をさせない
        }
    }
}
