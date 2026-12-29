using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Charu4.Core.Macro;
using Charu4.Core.Settings;

namespace Charu4.Views;

/// <summary>1 件の編集欄。Apply は入力を設定に書き込む処理、Label は今の入力での一覧の表示。</summary>
internal sealed record AppKeyEditor(FrameworkElement View, Action Apply, Func<string> Label);

/// <summary>
/// 設定画面の「アプリごとのキー設定」の一覧と編集欄。別の項目へ移っても編集した内容は items に残る (PST-09)。
/// 設定への保存は設定画面の OK で行い、キャンセルでは items ごと捨てる。
/// </summary>
internal sealed class AppKeyList
{
    public static readonly string[] MatchItems = { "前方一致", "後方一致", "含む", "完全一致" };

    private readonly List<AppKeySetting> _items;
    private readonly Func<AppKeySetting, AppKeyEditor> _buildEditor;
    private readonly ContentControl _host = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };

    /// <summary>編集欄に出している項目 (なければ -1)。</summary>
    private int _current = -1;
    private AppKeyEditor? _editor;
    private bool _loading;

    public ListBox List { get; } = new() { Height = 160, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray, Margin = new Thickness(0, 0, 0, 8) };
    public Button Add { get; } = new() { Content = "追加", MinWidth = 70 };
    public Button Delete { get; } = new() { Content = "削除", MinWidth = 70, Margin = new Thickness(12, 0, 0, 0) };

    /// <summary>一覧・追加と削除のボタン・編集欄。</summary>
    public FrameworkElement View { get; }

    /// <param name="items">編集する設定 (コピーを渡す)。追加・削除・編集をここに反映する。</param>
    public AppKeyList(List<AppKeySetting> items, Func<AppKeySetting, AppKeyEditor> buildEditor)
    {
        _items = items;
        _buildEditor = buildEditor;

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        buttons.Children.Add(Add);
        buttons.Children.Add(Delete);
        var view = new StackPanel();
        view.Children.Add(List);
        view.Children.Add(buttons);
        view.Children.Add(_host);
        View = view;

        foreach (var a in _items)
        {
            List.Items.Add(NewRow(a));
        }
        List.SelectionChanged += (_, _) =>
        {
            if (!_loading)
            {
                ApplyPending();
                Edit(List.SelectedIndex);
            }
        };
        Add.Click += (_, _) => OnAdd();
        Delete.Click += (_, _) => OnDelete();
        if (_items.Count > 0)
        {
            List.SelectedIndex = 0;
        }
    }

    /// <summary>一覧の 1 行の表示。</summary>
    public static string LabelOf(string title, int match, string pasteKey)
    {
        return $"{title}  ({MatchItems[Math.Clamp(match, 0, 3)]})  貼り付け {pasteKey}";
    }

    /// <summary>編集欄の内容を items に書き込む (別の項目へ移るときと、設定画面の OK)。</summary>
    public void ApplyPending()
    {
        if (_editor is not null)
        {
            _editor.Apply();
            SetText(_current, LabelOf(_items[_current]));
        }
    }

    private void OnAdd()
    {
        ApplyPending();
        var a = new AppKeySetting { Title = "新しいアプリ", Match = TitleMatch.Include };
        _items.Add(a);
        List.Items.Add(NewRow(a));
        Select(_items.Count - 1);
        List.ScrollIntoView(List.SelectedItem);
    }

    private void OnDelete()
    {
        int i = _current;
        if (i < 0)
        {
            return;
        }
        _loading = true;
        _items.RemoveAt(i);
        List.Items.RemoveAt(i);
        _loading = false;
        Select(Math.Min(Math.Max(i - 1, 0), _items.Count - 1));
    }

    private void Select(int i)
    {
        _loading = true;
        List.SelectedIndex = i;
        _loading = false;
        Edit(i);
    }

    private void Edit(int i)
    {
        _current = i;
        _editor = null;
        _host.Content = null;
        if (i < 0)
        {
            return;
        }
        var editor = _buildEditor(_items[i]);
        _editor = editor;
        // 入力に合わせて一覧の表示も変える
        editor.View.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => SetText(i, editor.Label())));
        editor.View.AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => SetText(i, editor.Label())));
        _host.Content = new Border
        {
            Child = editor.View,
            Padding = new Thickness(12),
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Gray,
            CornerRadius = new CornerRadius(4),
        };
    }

    private static string LabelOf(AppKeySetting a)
    {
        return LabelOf(a.Title, (int)a.Match, new HotKeySpec(a.Key.PasteMod, (int)a.Key.PasteVk).ToString());
    }

    private static ListBoxItem NewRow(AppKeySetting a)
    {
        var row = new ListBoxItem();
        SetText(row, LabelOf(a));
        return row;
    }

    private void SetText(int i, string text)
    {
        SetText((ListBoxItem)List.Items[i]!, text);
    }

    private static void SetText(ListBoxItem row, string text)
    {
        row.Content = text;
        AutomationProperties.SetName(row, text);
    }
}
