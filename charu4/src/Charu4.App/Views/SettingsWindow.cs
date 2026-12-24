using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Charu4.Core.Macro;
using Charu4.Core.Settings;
using Charu4.Core.Translation;
using Charu4.Interop;
using Microsoft.Win32;

namespace Charu4.Views;

/// <summary>
/// 設定画面 (旧 COptMainDialog と各タブ)。編集はコピーに対して行い、OK で反映する。
/// </summary>
internal sealed class SettingsWindow : Window
{
    private readonly Charu4Settings _s;
    private readonly Action<Charu4Settings?> _done;
    private readonly List<Action> _apply = new();
    private readonly ContentControl _page = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Dictionary<string, Func<UIElement>> _pages = new();
    private readonly Dictionary<string, UIElement> _built = new();
    private bool _finished;

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public SettingsWindow(Charu4Settings source, Action<Charu4Settings?> done)
    {
        _s = source.Clone();
        _done = done;
        Closed += (_, _) => Finish(null);

        _pages["一般"] = BuildGeneral;
        _pages["ポップアップ"] = BuildPopup;
        _pages["ストックモード"] = BuildStock;
        _pages["ビジュアル"] = BuildVisual;
        _pages["キー設定"] = BuildKeys;
        _pages["翻訳"] = BuildTranslate;

        // 左のページ一覧
        var nav = new ListBox { Width = 170, BorderThickness = new Thickness(0), Margin = new Thickness(8, 8, 0, 8) };
        foreach (var (name, glyph) in new[] { ("一般", ""), ("ポップアップ", ""), ("ストックモード", ""), ("ビジュアル", ""), ("キー設定", ""), ("翻訳", "\uF2B7") })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 6, 4, 6) };
            row.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
            row.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
            var item = new ListBoxItem { Content = row, Tag = name };
            System.Windows.Automation.AutomationProperties.SetName(item, name);
            nav.Items.Add(item);
        }
        nav.SelectionChanged += (_, _) =>
        {
            if (nav.SelectedItem is ListBoxItem { Tag: string tag })
            {
                ShowPage(tag);
            }
        };

        var ok = new Button { Content = "OK", MinWidth = 90, IsDefault = true };
        ok.SetResourceReference(StyleProperty, "AccentButtonStyle");
        ok.Click += (_, _) => Commit();
        var cancel = new Button { Content = "キャンセル", MinWidth = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(nav);
        Grid.SetColumn(_page, 1);
        root.Children.Add(_page);
        Grid.SetRow(buttons, 1);
        Grid.SetColumnSpan(buttons, 2);
        root.Children.Add(buttons);
        Content = root;

        nav.SelectedIndex = 0;
        WindowHelper.ShowDialog(this, "Charu4 の設定", 820, 680);
    }

    private void ShowPage(string name)
    {
        if (!_built.TryGetValue(name, out var el))
        {
            el = new ScrollViewer
            {
                Content = _pages[name](),
                Padding = new Thickness(20, 8, 20, 20),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            _built[name] = el;
        }
        _page.Content = el;
    }

    private void Commit()
    {
        foreach (var a in _apply)
        {
            a();
        }
        Finish(_s);
        Close();
    }

    private void Finish(Charu4Settings? result)
    {
        if (!_finished)
        {
            _finished = true;
            _done(result);
        }
    }

    // =====================================================================
    // 部品
    // =====================================================================

    private static readonly Thickness ItemGap = new(0, 0, 0, 8);

    private static StackPanel Panel()
    {
        return new StackPanel { MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
    }

    private static void AddTo(Panel p, UIElement e)
    {
        if (e is FrameworkElement fe && fe.Margin == default)
        {
            fe.Margin = ItemGap;
        }
        p.Children.Add(e);
    }

    private static TextBlock Section(string text)
    {
        return new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, FontSize = 16, Margin = new Thickness(0, 12, 0, 8) };
    }

    private static TextBlock Note(string text)
    {
        return new TextBlock { Text = text, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    }

    /// <summary>見出し付きの入力欄。</summary>
    private static StackPanel Labeled(string header, FrameworkElement control)
    {
        var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
        p.Children.Add(new TextBlock { Text = header, Margin = new Thickness(0, 0, 0, 4) });
        p.Children.Add(control);
        return p;
    }

    private CheckBox Check(string text, Func<bool> get, Action<bool> set)
    {
        var c = new CheckBox { Content = text, IsChecked = get() };
        _apply.Add(() => set(c.IsChecked == true));
        return c;
    }

    /// <summary>整数の入力欄。範囲外は丸め、数値でなければ元の値のまま。</summary>
    private static TextBox NumberBox(int value, int min, int max, double width)
    {
        var t = new TextBox { Text = value.ToString(), Width = width, HorizontalAlignment = HorizontalAlignment.Left };
        InputMethod.SetIsInputMethodEnabled(t, false);
        t.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(c => char.IsDigit(c) || c == '-');
        t.LostFocus += (_, _) =>
        {
            if (int.TryParse(t.Text, out var v))
            {
                t.Text = Math.Clamp(v, min, max).ToString();
            }
        };
        return t;
    }

    private static bool TryNumber(TextBox t, int min, int max, out int value)
    {
        if (int.TryParse(t.Text.Trim(), out var v))
        {
            value = Math.Clamp(v, min, max);
            return true;
        }
        value = 0;
        return false;
    }

    private StackPanel Number(string header, Func<int> get, Action<int> set, int min = 0, int max = 100000, string? suffix = null)
    {
        var n = NumberBox(get(), min, max, 220);
        _apply.Add(() =>
        {
            if (TryNumber(n, min, max, out var v))
            {
                set(v);
            }
        });
        return Labeled(suffix is null ? header : $"{header} ({suffix})", n);
    }

    private StackPanel Combo(string header, string[] items, Func<int> get, Action<int> set)
    {
        var c = new ComboBox { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var i in items)
        {
            c.Items.Add(i);
        }
        c.SelectedIndex = Math.Clamp(get(), 0, items.Length - 1);
        _apply.Add(() => set(Math.Max(c.SelectedIndex, 0)));
        return Labeled(header, c);
    }

    private StackPanel Text(string header, Func<string> get, Action<string> set, double width = 360)
    {
        var t = new TextBox { Text = get(), Width = width, HorizontalAlignment = HorizontalAlignment.Left };
        _apply.Add(() => set(t.Text));
        return Labeled(header, t);
    }

    /// <summary><see cref="Text"/> / <see cref="Number"/> の入力欄。</summary>
    private static TextBox BoxOf(StackPanel labeled)
    {
        return labeled.Children.OfType<TextBox>().Single();
    }

    private static StackPanel Row(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0 && items[i] is FrameworkElement fe)
            {
                fe.Margin = new Thickness(12, 0, 0, 0);
            }
            p.Children.Add(items[i]);
        }
        return p;
    }

    /// <summary>キーを押して設定するホットキー入力欄。</summary>
    private sealed class HotKeyBox : TextBox
    {
        public HotKeyModifiers Mod { get; private set; }
        public uint Vk { get; private set; }

        public HotKeyBox(HotKeyModifiers mod, uint vk)
        {
            // 派生クラスには TextBox の暗黙スタイル (Fluent) が当たらないので明示する
            SetResourceReference(StyleProperty, typeof(TextBox));
            Mod = mod;
            Vk = vk;
            IsReadOnly = true;
            IsReadOnlyCaretVisible = false;
            Width = 220;
            HorizontalAlignment = HorizontalAlignment.Left;
            InputMethod.SetIsInputMethodEnabled(this, false);
            Placeholder.Set(this, "ここでキーを押す");
            Refresh();
            PreviewKeyDown += OnKey;
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            var k = e.Key switch
            {
                Key.System => e.SystemKey,
                Key.ImeProcessed => e.ImeProcessedKey,
                _ => e.Key,
            };
            if (k is Key.Tab)
            {
                return;
            }
            e.Handled = true;
            var mods = Keyboard.Modifiers;
            if (k is Key.Back or Key.Delete && !mods.HasFlag(ModifierKeys.Control) && !mods.HasFlag(ModifierKeys.Alt))
            {
                Mod = HotKeyModifiers.None;
                Vk = 0;
                Refresh();
                return;
            }
            if (k is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            {
                return;
            }
            var m = HotKeyModifiers.None;
            if (mods.HasFlag(ModifierKeys.Control))
            {
                m |= HotKeyModifiers.Control;
            }
            if (mods.HasFlag(ModifierKeys.Shift))
            {
                m |= HotKeyModifiers.Shift;
            }
            if (mods.HasFlag(ModifierKeys.Alt))
            {
                m |= HotKeyModifiers.Alt;
            }
            if (mods.HasFlag(ModifierKeys.Windows))
            {
                m |= HotKeyModifiers.Win;
            }
            Mod = m;
            Vk = (uint)KeyInterop.VirtualKeyFromKey(k);
            Refresh();
        }

        private void Refresh()
        {
            Text = Vk == 0 ? "" : new HotKeySpec(Mod, (int)Vk).ToString();
        }
    }

    private StackPanel HotKey(string header, Func<(HotKeyModifiers, uint)> get, Action<HotKeyModifiers, uint> set)
    {
        var (m, v) = get();
        var h = new HotKeyBox(m, v);
        _apply.Add(() => set(h.Mod, h.Vk));
        return Labeled(header, h);
    }

    // =====================================================================
    // ページ
    // =====================================================================

    private UIElement BuildGeneral()
    {
        var e = _s.Etc;
        var p = Panel();
        AddTo(p, Section("動作"));
        AddTo(p, Check("リストから選んだ文字列をクリップボードにも残す", () => e.ToClipboard, v => e.ToClipboard = v));
        AddTo(p, Check("コピーした画像も履歴に記録する", () => e.RecordImage, v => e.RecordImage = v));
        AddTo(p, Check("選択文字列を UI Automation で取得する (取得できないときはコピーキー)", () => e.SelectionByUia, v => e.SelectionByUia = v));
        AddTo(p, Combo("トレイアイコンをクリックしたとき", new[] { "ポップアップを表示", "ストックモード切り替え" }, () => e.IconClickAction, v => e.IconClickAction = v));
        AddTo(p, Check("データを保存しない (テスト用)", () => e.DontSave, v => e.DontSave = v));
        var startup = new CheckBox { Content = "Windows の起動時に Charu4 を起動する", IsChecked = IsStartupEnabled() };
        _apply.Add(() => SetStartup(startup.IsChecked == true));
        AddTo(p, startup);

        AddTo(p, Section("タイマー"));
        AddTo(p, Number("ストックモードの貼り付け先監視間隔", () => e.ActiveTime, v => e.ActiveTime = v, 0, 60000, "ms"));

        AddTo(p, Section("データ・ログ"));
        AddTo(p, Note($"データファイル: {_s.DataFile}\n設定ファイル: {_s.FilePath}"));
        AddTo(p, Check("デバッグログを出力する", () => _s.Debug, v => _s.Debug = v));
        return p;
    }

    private UIElement BuildPopup()
    {
        var pop = _s.Popup;
        var p = Panel();
        AddTo(p, Section("ホットキー"));
        AddTo(p, Row(
            HotKey("ポップアップ", () => (pop.PopupKeyMod, pop.PopupKey), (m, v) => { pop.PopupKeyMod = m; pop.PopupKey = v; }),
            HotKey("ストックモード切り替え", () => (pop.FifoKeyMod, pop.FifoKey), (m, v) => { pop.FifoKeyMod = m; pop.FifoKey = v; })));
        AddTo(p, Note("入力欄をクリックしてキーを押すと設定されます (Back/Delete で解除)。"));

        AddTo(p, Section("表示位置"));
        AddTo(p, Combo("ポップアップの出現位置", new[] { "キャレット位置", "マウスカーソル位置", "画面左上", "画面右上", "画面中央", "画面左下", "画面右下" },
            () => (int)pop.Position, v => pop.Position = (PopupPosition)v));

        AddTo(p, Section("ツリー"));
        AddTo(p, Check("選択位置を保持する", () => pop.HoldSelect, v => pop.HoldSelect = v));
        AddTo(p, Note("文字を入力すると、その場で絞り込みます (タイトル・本文のあいまい検索)。"));
        return p;
    }

    private UIElement BuildStock()
    {
        var f = _s.Stock;
        var p = Panel();
        AddTo(p, Note("ストックモード中はコピーした文字列がワンタイム項目として溜まり、貼り付けキーで順番に貼り付けられます。"));
        AddTo(p, Note("先にコピーしたものから順に貼り付け、すべて貼り付けるとストックモードを終了します。"));
        AddTo(p, Check("同じ文字列を続けてコピーしたら記録しない", () => f.Duplication, v => f.Duplication = v));
        return p;
    }

    private UIElement BuildVisual()
    {
        var v = _s.Visual;
        var p = Panel();
        AddTo(p, Section("文字"));
        var fonts = new ComboBox { IsEditable = true, Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var name in new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS UI Gothic", "BIZ UDPGothic", "Segoe UI", "Consolas" })
        {
            fonts.Items.Add(name);
        }
        fonts.Text = v.FontName;
        _apply.Add(() =>
        {
            var t = fonts.Text;
            if (string.IsNullOrWhiteSpace(t) && fonts.SelectedItem is string sel)
            {
                t = sel;
            }
            if (!string.IsNullOrWhiteSpace(t))
            {
                v.FontName = t;
            }
        });
        AddTo(p, Row(Labeled("フォント", fonts), Number("サイズ", () => v.FontSize / 10, x => v.FontSize = x * 10, 6, 48, "pt")));

        AddTo(p, Section("色"));
        AddTo(p, ColorRow("背景色", () => v.BackColor, x => v.BackColor = x));
        AddTo(p, ColorRow("文字色", () => v.TextColor, x => v.TextColor = x));
        AddTo(p, ColorRow("枠の色", () => v.BorderColor, x => v.BorderColor = x));
        return p;
    }

    private UIElement ColorRow(string label, Func<int> get, Action<int> set)
    {
        int value = get();
        var swatch = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Gray,
            Background = new SolidColorBrush(PopupVisual.ToColor(value)),
        };
        var button = new Button { Content = label + "...", MinWidth = 120 };
        button.Click += (_, _) =>
        {
            if (ColorDialog.Show(WindowHelper.Hwnd(this), value) is { } c)
            {
                value = c;
                swatch.Background = new SolidColorBrush(PopupVisual.ToColor(value));
            }
        };
        _apply.Add(() => set(value));
        var p = Row(swatch, button);
        p.VerticalAlignment = VerticalAlignment.Center;
        return p;
    }

    private static readonly string[] MethodItems = { "キー送信 (標準)", "メッセージ送信" };
    private static readonly string[] MatchItems = { "前方一致", "後方一致", "含む", "完全一致" };

    private UIElement BuildKeys()
    {
        var k = _s.Keys;
        var p = Panel();
        AddTo(p, Section("標準のコピー・貼り付けキー"));
        AddTo(p, KeyEditor(k.Default));
        AddTo(p, Number("履歴に記録する最大サイズ", () => k.HistoryLimit, x => k.HistoryLimit = x, -1, 1000000, "KB, -1 で無制限"));

        AddTo(p, Section("アプリごとのキー設定"));
        AddTo(p, Note("ウィンドウタイトルが一致したアプリでは、こちらのキー設定で貼り付けます。"));
        var list = new ListBox { Height = 160, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray };
        var items = k.AppKeys.Select(a => a.Clone()).ToList();
        _apply.Add(() => k.AppKeys = items);
        void Reload(int select)
        {
            list.Items.Clear();
            foreach (var a in items)
            {
                list.Items.Add($"{a.Title}  ({MatchItems[Math.Clamp((int)a.Match, 0, 3)]})  貼り付け {new HotKeySpec(a.Key.PasteMod, (int)a.Key.PasteVk)}");
            }
            list.SelectedIndex = Math.Min(select, items.Count - 1);
        }
        Reload(0);

        var editorHost = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var applyEditor = new List<Action>();
        void Edit(int i)
        {
            applyEditor.Clear();
            if (i < 0 || i >= items.Count)
            {
                editorHost.Content = null;
                return;
            }
            var a = items[i];
            var title = new TextBox { Text = a.Title, Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
            var match = new ComboBox { MinWidth = 140 };
            foreach (var m in MatchItems)
            {
                match.Items.Add(m);
            }
            match.SelectedIndex = Math.Clamp((int)a.Match, 0, 3);
            var limit = NumberBox(a.HistoryLimit, -1, 1000000, 200);
            var before = _apply.Count;
            var keyEditor = KeyEditor(a.Key);
            // KeyEditor が _apply に登録した処理はこの編集欄専用に移す
            var added = _apply.Skip(before).ToList();
            _apply.RemoveRange(before, _apply.Count - before);
            applyEditor.Add(() =>
            {
                a.Title = title.Text;
                a.Match = (TitleMatch)Math.Max(match.SelectedIndex, 0);
                a.HistoryLimit = TryNumber(limit, -1, 1000000, out var lv) ? lv : -1;
                foreach (var x in added)
                {
                    x();
                }
            });
            var save = new Button { Content = "この内容で更新", HorizontalAlignment = HorizontalAlignment.Left };
            save.Click += (_, _) =>
            {
                foreach (var x in applyEditor)
                {
                    x();
                }
                Reload(i);
            };
            var panel = new StackPanel();
            AddTo(panel, Row(Labeled("ウィンドウタイトル", title), Labeled("一致方法", match)));
            AddTo(panel, keyEditor);
            AddTo(panel, Labeled("履歴に記録する最大サイズ (KB, -1 で無制限)", limit));
            AddTo(panel, save);
            editorHost.Content = new Border
            {
                Child = panel,
                Padding = new Thickness(12),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Gray,
                CornerRadius = new CornerRadius(4),
            };
        }
        list.SelectionChanged += (_, _) => Edit(list.SelectedIndex);
        Edit(list.SelectedIndex);
        // OK 時に編集中の内容も反映
        _apply.Insert(0, () =>
        {
            foreach (var x in applyEditor)
            {
                x();
            }
        });

        var add = new Button { Content = "追加", MinWidth = 70 };
        add.Click += (_, _) =>
        {
            items.Add(new AppKeySetting { Title = "新しいアプリ", Match = TitleMatch.Include });
            Reload(items.Count - 1);
        };
        var del = new Button { Content = "削除", MinWidth = 70 };
        del.Click += (_, _) =>
        {
            int i = list.SelectedIndex;
            if (i >= 0)
            {
                applyEditor.Clear();
                items.RemoveAt(i);
                Reload(Math.Max(i - 1, 0));
            }
        };
        AddTo(p, list);
        AddTo(p, Row(add, del));
        AddTo(p, editorHost);
        return p;
    }

    private UIElement BuildTranslate()
    {
        var t = _s.Translate;
        var p = Panel();
        var mod = TranslateSettings.ModifiersFor(_s.Popup.PopupKeyMod);
        AddTo(p, Note($"ポップアップを出して「{new HotKeySpec(mod, 'E')}」のように修飾キー + 言語のキーを押すと、直近の履歴を下のすべての言語に翻訳して一覧に出します。" +
            "Claude Code (claude コマンド) を使い、対象の履歴は Anthropic に送信されます。"));

        var enabled = Check("翻訳を使う", () => t.Enabled, v => t.Enabled = v);
        var checkResult = Note("オンにするときに、claude コマンドが使えるかを短い例文 (Hello) で確認します。履歴は送信しません。");
        System.Windows.Automation.AutomationProperties.SetAutomationId(checkResult, "TranslateCheckResult");
        AddTo(p, enabled);
        AddTo(p, checkResult);

        AddTo(p, Section("言語"));
        AddTo(p, Note("言語名は AI にそのまま渡します (例: English、British English、Japanese)。キーは英数字 1 文字で、空なら言語名から自動で決めます。"));
        var rows = new StackPanel();
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.OrangeRed, Margin = ItemGap };
        System.Windows.Automation.AutomationProperties.SetAutomationId(warning, "TranslateKeyWarning");
        var editors = new List<(TextBox Name, TextBox Key)>();
        List<TranslateLanguage> Current()
        {
            return editors.Select(x => new TranslateLanguage(x.Name.Text.Trim(), x.Key.Text)).Where(l => l.Name.Length > 0).ToList();
        }
        void CheckKeys()
        {
            var w = TranslateSettings.KeyWarnings(Current(), _s.Popup.PopupKeyMod, _s.Popup.PopupKey);
            warning.Text = string.Join("\n", w);
            warning.Visibility = w.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        void AddRow(TranslateLanguage l)
        {
            var name = new TextBox { Text = l.Name, Width = 300 };
            var key = new TextBox { Text = l.Key, Width = 60, MaxLength = 1, CharacterCasing = CharacterCasing.Upper };
            InputMethod.SetIsInputMethodEnabled(key, false);
            System.Windows.Automation.AutomationProperties.SetName(name, "言語名");
            System.Windows.Automation.AutomationProperties.SetName(key, "言語のキー");
            var del = new Button { Content = "削除", MinWidth = 70 };
            var row = Row(name, key, del);
            row.Margin = ItemGap;
            var editor = (name, key);
            del.Click += (_, _) =>
            {
                editors.Remove(editor);
                rows.Children.Remove(row);
                CheckKeys();
            };
            name.TextChanged += (_, _) => CheckKeys();
            key.TextChanged += (_, _) => CheckKeys();
            editors.Add(editor);
            rows.Children.Add(row);
        }
        foreach (var l in t.Languages)
        {
            AddRow(l);
        }
        CheckKeys();
        var add = new Button { Content = "言語を追加", HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += (_, _) =>
        {
            AddRow(new TranslateLanguage("", ""));
            editors[^1].Name.Focus();
        };
        AddTo(p, rows);
        AddTo(p, warning);
        AddTo(p, add);
        _apply.Add(() =>
        {
            var l = Current();
            // 1 つもなければ既定 (英語と OS の表示言語)
            t.Languages = l.Count > 0 ? TranslateSettings.AssignKeys(l) : TranslateSettings.DefaultLanguages(System.Globalization.CultureInfo.CurrentUICulture);
        });

        AddTo(p, Section("対象の履歴"));
        AddTo(p, Number("まとめて翻訳する件数", () => t.Recent, v => t.Recent = v, TranslateSettings.MinRecent, TranslateSettings.MaxRecent));
        AddTo(p, Number("2 件目以降を自動で送る上限", () => t.MaxChars, v => t.MaxChars = v, 0, 20000, "文字"));

        AddTo(p, Section("claude コマンド"));
        var model = Text("モデル", () => t.Model, v => t.Model = v.Trim());
        var timeout = Number("待つ時間", () => t.Timeout, v => t.Timeout = v, 1, 600, "秒");
        var command = Text("コマンドの場所 (空なら自動で探す)", () => t.Command, v => t.Command = v.Trim());
        AddTo(p, model);
        AddTo(p, timeout);
        AddTo(p, command);

        // オンにしたら、まず画面の値 (まだ保存していない) で claude を試し、使えたときだけチェックを付ける
        bool confirmed = false;
        enabled.Checked += async (_, _) =>
        {
            if (confirmed)
            {
                return;
            }
            enabled.IsChecked = false;
            enabled.IsEnabled = false;
            checkResult.Text = "claude コマンドを確認しています…";
            var trial = new TranslateSettings
            {
                Model = BoxOf(model).Text.Trim(),
                Timeout = TryNumber(BoxOf(timeout), 1, 600, out var sec) ? sec : t.Timeout,
                Command = BoxOf(command).Text.Trim(),
            };
            using var cancel = new CancellationTokenSource();
            void Stop(object? sender, EventArgs e)
            {
                cancel.Cancel();
            }
            Closed += Stop;
            try
            {
                var sample = await Task.Run(() => ClaudeTranslator.CheckAsync(trial, cancel.Token));
                checkResult.Text = $"claude コマンドを使えることを確認しました (Hello → {sample})。OK を押すと有効になります。";
                confirmed = true;
                enabled.IsChecked = true;
                confirmed = false;
            }
            catch (OperationCanceledException)
            {
                // 設定画面を閉じた
            }
            catch (Exception ex)
            {
                checkResult.Text = $"オンにできませんでした。{(ex is TranslationException ? ex.Message : "確認中にエラーが起きました。")}";
                if (ex is not TranslationException)
                {
                    Log.Error("TranslateCheck", ex);
                }
            }
            finally
            {
                Closed -= Stop;
                enabled.IsEnabled = true;
            }
        };
        return p;
    }

    private StackPanel KeyEditor(CopyPasteKey key)
    {
        var p = new StackPanel();
        AddTo(p, Combo("送信方法", MethodItems, () => key.Method == KeySendMethod.Message ? 1 : 0, v => key.Method = v == 1 ? KeySendMethod.Message : KeySendMethod.Event));
        AddTo(p, Row(
            HotKey("コピーキー", () => (key.CopyMod, key.CopyVk), (m, v) => { key.CopyMod = m; key.CopyVk = v; }),
            HotKey("貼り付けキー", () => (key.PasteMod, key.PasteVk), (m, v) => { key.PasteMod = m; key.PasteVk = v; })));
        AddTo(p, Row(
            Number("コピー待ち", () => key.CopyWait, v => key.CopyWait = v, 0, 10000, "ms"),
            Number("貼り付け待ち", () => key.PasteWait, v => key.PasteWait = v, 0, 10000, "ms")));
        AddTo(p, Row(
            Text("コピーメッセージ (16進 msg,wParam,lParam)", () => key.CopyMessage.ToString(), v => key.CopyMessage = WindowsMessage.Parse(v, key.CopyMessage), 260),
            Text("貼り付けメッセージ", () => key.PasteMessage.ToString(), v => key.PasteMessage = WindowsMessage.Parse(v, key.PasteMessage), 260)));
        return p;
    }

    // =====================================================================
    // スタートアップ登録
    // =====================================================================

    private static bool IsStartupEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(AppController.AppName) is string;
    }

    private static void SetStartup(bool on)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
        {
            k.SetValue(AppController.AppName, $"\"{Environment.ProcessPath}\"");
        }
        else if (k.GetValue(AppController.AppName) is not null)
        {
            k.DeleteValue(AppController.AppName);
        }
    }
}
