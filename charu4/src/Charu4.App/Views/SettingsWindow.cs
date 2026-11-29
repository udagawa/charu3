using Charu4.Core.Macro;
using Charu4.Core.Settings;
using Charu4.Interop;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using VirtualKey = Windows.System.VirtualKey;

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

        var nav = new NavigationView
        {
            PaneDisplayMode = NavigationViewPaneDisplayMode.Left,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
            IsSettingsVisible = false,
            IsPaneToggleButtonVisible = false,
            OpenPaneLength = 160,
            Content = _page,
        };
        foreach (var (name, glyph) in new[] { ("一般", ""), ("ポップアップ", ""), ("ストックモード", ""), ("ビジュアル", ""), ("キー設定", "") })
        {
            nav.MenuItems.Add(new NavigationViewItem { Content = name, Tag = name, Icon = new FontIcon { Glyph = glyph } });
        }
        nav.SelectionChanged += (_, e) =>
        {
            if (e.SelectedItem is NavigationViewItem { Tag: string tag })
            {
                ShowPage(tag);
            }
        };

        var ok = new Button { Content = "OK", MinWidth = 90, Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        ok.Click += (_, _) => Commit();
        var cancel = new Button { Content = "キャンセル", MinWidth = 90 };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var root = new Grid { Background = (Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"] };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(nav);
        Grid.SetRow(buttons, 1);
        root.Children.Add(buttons);
        Content = root;

        nav.SelectedItem = nav.MenuItems[0];
        WindowHelper.ShowDialog(this, "Charu4 の設定", 760, 680);
    }

    private void ShowPage(string name)
    {
        if (!_built.TryGetValue(name, out var el))
        {
            el = new ScrollViewer { Content = _pages[name](), Padding = new Thickness(20, 8, 20, 20) };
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

    private static StackPanel Panel()
    {
        return new StackPanel { Spacing = 8, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
    }

    private static TextBlock Section(string text)
    {
        return new TextBlock { Text = text, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 16, Margin = new Thickness(0, 12, 0, 0) };
    }

    private static TextBlock Note(string text)
    {
        return new TextBlock { Text = text, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    }

    private CheckBox Check(string text, Func<bool> get, Action<bool> set)
    {
        var c = new CheckBox { Content = text, IsChecked = get() };
        _apply.Add(() => set(c.IsChecked == true));
        return c;
    }

    private NumberBox Number(string header, Func<int> get, Action<int> set, int min = 0, int max = 100000, string? suffix = null)
    {
        var n = new NumberBox
        {
            Header = suffix is null ? header : $"{header} ({suffix})",
            Value = get(),
            Minimum = min,
            Maximum = max,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _apply.Add(() =>
        {
            if (!double.IsNaN(n.Value))
            {
                set((int)n.Value);
            }
        });
        return n;
    }

    private ComboBox Combo(string header, string[] items, Func<int> get, Action<int> set)
    {
        var c = new ComboBox { Header = header, MinWidth = 220 };
        foreach (var i in items)
        {
            c.Items.Add(i);
        }
        c.SelectedIndex = Math.Clamp(get(), 0, items.Length - 1);
        _apply.Add(() => set(Math.Max(c.SelectedIndex, 0)));
        return c;
    }

    private TextBox Text(string header, Func<string> get, Action<string> set, double width = 360)
    {
        var t = new TextBox { Header = header, Text = get(), Width = width, HorizontalAlignment = HorizontalAlignment.Left };
        _apply.Add(() => set(t.Text));
        return t;
    }

    private static StackPanel Row(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foreach (var i in items)
        {
            p.Children.Add(i);
        }
        return p;
    }

    /// <summary>キーを押して設定するホットキー入力欄。</summary>
    private sealed class HotKeyBox : TextBox
    {
        public HotKeyModifiers Mod { get; private set; }
        public uint Vk { get; private set; }

        public HotKeyBox(string header, HotKeyModifiers mod, uint vk)
        {
            Header = header;
            Mod = mod;
            Vk = vk;
            IsReadOnly = true;
            Width = 220;
            HorizontalAlignment = HorizontalAlignment.Left;
            PlaceholderText = "ここでキーを押す";
            Refresh();
            PreviewKeyDown += OnKey;
        }

        private static bool Down(VirtualKey k)
        {
            return InputKeyboardSource.GetKeyStateForCurrentThread(k).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        }

        private void OnKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            var k = e.Key;
            if (k is VirtualKey.Tab)
            {
                return;
            }
            e.Handled = true;
            if (k is VirtualKey.Back or VirtualKey.Delete && !Down(VirtualKey.Control) && !Down(VirtualKey.Menu))
            {
                Mod = HotKeyModifiers.None;
                Vk = 0;
                Refresh();
                return;
            }
            if (k is VirtualKey.Shift or VirtualKey.Control or VirtualKey.Menu or VirtualKey.LeftWindows or VirtualKey.RightWindows
                or VirtualKey.LeftShift or VirtualKey.RightShift or VirtualKey.LeftControl or VirtualKey.RightControl
                or VirtualKey.LeftMenu or VirtualKey.RightMenu)
            {
                return;
            }
            var m = HotKeyModifiers.None;
            if (Down(VirtualKey.Control))
            {
                m |= HotKeyModifiers.Control;
            }
            if (Down(VirtualKey.Shift))
            {
                m |= HotKeyModifiers.Shift;
            }
            if (Down(VirtualKey.Menu))
            {
                m |= HotKeyModifiers.Alt;
            }
            if (Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows))
            {
                m |= HotKeyModifiers.Win;
            }
            Mod = m;
            Vk = (uint)k;
            Refresh();
        }

        private void Refresh()
        {
            Text = Vk == 0 ? "" : new HotKeySpec(Mod, (int)Vk, false).ToString();
        }
    }

    private HotKeyBox HotKey(string header, Func<(HotKeyModifiers, uint)> get, Action<HotKeyModifiers, uint> set)
    {
        var (m, v) = get();
        var h = new HotKeyBox(header, m, v);
        _apply.Add(() => set(h.Mod, h.Vk));
        return h;
    }

    // =====================================================================
    // ページ
    // =====================================================================

    private UIElement BuildGeneral()
    {
        var e = _s.Etc;
        var p = Panel();
        p.Children.Add(Section("動作"));
        p.Children.Add(Check("リストから選んだ文字列をクリップボードにも残す", () => e.ToClipboard, v => e.ToClipboard = v));
        p.Children.Add(Check("コピーした画像も履歴に記録する", () => e.RecordImage, v => e.RecordImage = v));
        p.Children.Add(Check("選択文字列を UI Automation で取得する (取得できないときはコピーキー)", () => e.SelectionByUia, v => e.SelectionByUia = v));
        p.Children.Add(Combo("トレイアイコンをクリックしたとき", new[] { "ポップアップを表示", "ストックモード切り替え" }, () => e.IconClickAction, v => e.IconClickAction = v));
        p.Children.Add(Check("Word の貼り付け不具合に対応する", () => e.WordBug, v => e.WordBug = v));
        p.Children.Add(Check("データを保存しない (テスト用)", () => e.DontSave, v => e.DontSave = v));
        var startup = new CheckBox { Content = "Windows の起動時に Charu4 を起動する", IsChecked = IsStartupEnabled() };
        _apply.Add(() => SetStartup(startup.IsChecked == true));
        p.Children.Add(startup);

        p.Children.Add(Section("タイマー・待ち時間"));
        p.Children.Add(Row(
            Number("クリップボード監視の再設定間隔", () => e.SelfDiagnosisTime, v => e.SelfDiagnosisTime = v, 0, 600000, "ms, 0 で無効"),
            Number("ストックモードの貼り付け先監視間隔", () => e.ActiveTime, v => e.ActiveTime = v, 0, 60000, "ms")));
        p.Children.Add(Row(
            Number("選択文字列取得の再試行回数", () => e.CopyWaitCount, v => e.CopyWaitCount = v, 0, 100),
            Number("貼り付けの再試行回数", () => e.PasteWaitCount, v => e.PasteWaitCount = v, 0, 100)));

        p.Children.Add(Section("データ・ログ"));
        p.Children.Add(Note($"データファイル: {_s.DataFile}\n設定ファイル: {_s.FilePath}"));
        p.Children.Add(Check("デバッグログを出力する", () => _s.Debug, v => _s.Debug = v));
        return p;
    }

    private static readonly string[] DoubleTapItems = { "使わない (下のキー)", "Shift 2 度押し", "Ctrl 2 度押し", "Alt 2 度押し" };

    private UIElement BuildPopup()
    {
        var pop = _s.Popup;
        var p = Panel();
        p.Children.Add(Section("ホットキー"));
        p.Children.Add(Row(
            HotKey("ポップアップ", () => (pop.PopupKeyMod, pop.PopupKey), (m, v) => { pop.PopupKeyMod = m; pop.PopupKey = v; }),
            Combo("修飾キー 2 度押し", DoubleTapItems, () => pop.PopupKeyDoubleClick, v => pop.PopupKeyDoubleClick = v),
            Number("2 度押し判定", () => pop.DoubleClickPopupTime, v => pop.DoubleClickPopupTime = v, 50, 2000, "ms")));
        p.Children.Add(Row(
            HotKey("ストックモード切り替え", () => (pop.FifoKeyMod, pop.FifoKey), (m, v) => { pop.FifoKeyMod = m; pop.FifoKey = v; }),
            Combo("修飾キー 2 度押し", DoubleTapItems, () => pop.FifoKeyDoubleClick, v => pop.FifoKeyDoubleClick = v),
            Number("2 度押し判定", () => pop.DoubleClickFifoTime, v => pop.DoubleClickFifoTime = v, 50, 2000, "ms")));
        p.Children.Add(Note("入力欄をクリックしてキーを押すと設定されます (Back/Delete で解除)。"));

        p.Children.Add(Section("表示位置"));
        p.Children.Add(Combo("ポップアップの出現位置", new[] { "キャレット位置", "マウスカーソル位置", "画面左上", "画面右上", "画面中央", "画面左下", "画面右下" },
            () => (int)pop.Position, v => pop.Position = (PopupPosition)v));
        p.Children.Add(Row(
            Number("キャレット位置の補正 X", () => pop.CaretOffsetX, v => pop.CaretOffsetX = v, -2000, 2000, "px"),
            Number("補正 Y", () => pop.CaretOffsetY, v => pop.CaretOffsetY = v, -2000, 2000, "px")));
        p.Children.Add(Check("画面からはみ出さないように補正する", () => pop.ReviseOutOfDesktop, v => pop.ReviseOutOfDesktop = v));

        p.Children.Add(Section("ツリー"));
        p.Children.Add(Check("選択位置を保持する", () => pop.HoldSelect, v => pop.HoldSelect = v));
        p.Children.Add(Check("フォルダの開閉状態を保持する", () => pop.HoldFolder, v => pop.HoldFolder = v));
        p.Children.Add(Check("フォルダを開いたら他のフォルダを閉じる", () => pop.SingleExpand, v => pop.SingleExpand = v));
        p.Children.Add(Check("ポップアップ表示中は IME をオフにする", () => pop.AutoImeOff, v => pop.AutoImeOff = v));

        p.Children.Add(Section("文字を入力したとき"));
        p.Children.Add(Check("その場で絞り込む (タイトル・本文のあいまい検索。オフにすると下のクイックアクセス)", () => pop.TypeToFilter, v => pop.TypeToFilter = v));
        p.Children.Add(Section("クイックアクセス (タイトルの頭文字で選択)"));
        p.Children.Add(Check("一定時間入力がなければ決定する", () => pop.QuickEnter, v => pop.QuickEnter = v));
        p.Children.Add(Check("大文字・小文字を区別しない", () => pop.QuickIgnoreCase, v => pop.QuickIgnoreCase = v));
        p.Children.Add(Number("確定までの時間", () => pop.QuickTime, v => pop.QuickTime = v, 50, 5000, "ms"));

        p.Children.Add(Section("画面の隅にマウスを置いたらポップアップ"));
        var corners = new[] { ("左上", 0x02), ("右上", 0x04), ("左下", 0x08), ("右下", 0x10) };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var (name, bit) in corners)
        {
            row.Children.Add(Check(name, () => (pop.CornerPopup & bit) != 0, v => pop.CornerPopup = v ? pop.CornerPopup | bit : pop.CornerPopup & ~bit));
        }
        p.Children.Add(row);
        p.Children.Add(Row(
            Number("判定間隔", () => pop.CornerPopupTime, v => pop.CornerPopupTime = v, 50, 5000, "ms"),
            Number("隅とみなす範囲", () => pop.CornerPopupPix, v => pop.CornerPopupPix = v, 0, 100, "px")));
        return p;
    }

    private UIElement BuildStock()
    {
        var f = _s.Stock;
        var p = Panel();
        p.Children.Add(Note("ストックモード中はコピーした文字列がワンタイム項目として溜まり、貼り付けキーで順番に貼り付けられます。"));
        p.Children.Add(Combo("貼り付ける順番", new[] { "順番を変えない (通常の貼り付け)", "先にコピーしたものから (FIFO)", "後にコピーしたものから (LIFO)" },
            () => f.FifoMode, v => f.FifoMode = v));
        p.Children.Add(Check("同じ文字列を続けてコピーしたら記録しない", () => f.Duplication, v => f.Duplication = v));
        p.Children.Add(Check("ワンタイム項目が無くなってもクリップボードを空にしない", () => f.NoClear, v => f.NoClear = v));
        p.Children.Add(Check("ワンタイム項目が無くなったらストックモードを終了する", () => f.AllClearOff, v => f.AllClearOff = v));
        p.Children.Add(Check("ストックモード終了時にワンタイム項目を消す", () => f.OffClear, v => f.OffClear = v));
        p.Children.Add(Section("効果音"));
        p.Children.Add(Check("コピー時に音を鳴らす", () => f.CopySound, v => f.CopySound = v));
        p.Children.Add(Check("貼り付け時に音を鳴らす", () => f.PasteSound, v => f.PasteSound = v));
        var wave = Text("WAVE ファイル", () => f.WaveFile, v => f.WaveFile = v);
        var browse = new Button { Content = "参照...", VerticalAlignment = VerticalAlignment.Bottom };
        browse.Click += (_, _) =>
        {
            var path = Win32Dialogs.OpenFile("WAVE ファイル (*.wav)|*.wav|すべてのファイル (*.*)|*.*", null, null, WindowHelper.Hwnd(this));
            if (path is not null)
            {
                wave.Text = path;
            }
        };
        p.Children.Add(Row(wave, browse));
        return p;
    }

    private UIElement BuildVisual()
    {
        var v = _s.Visual;
        var p = Panel();
        p.Children.Add(Section("文字"));
        var fonts = new ComboBox { Header = "フォント", IsEditable = true, Width = 300, Text = v.FontName };
        foreach (var name in new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS UI Gothic", "BIZ UDPGothic", "Segoe UI", "Consolas" })
        {
            fonts.Items.Add(name);
        }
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
        p.Children.Add(Row(fonts, Number("サイズ", () => v.FontSize / 10, x => v.FontSize = x * 10, 6, 48, "pt")));

        p.Children.Add(Section("色"));
        p.Children.Add(ColorRow("背景色", () => v.BackColor, x => v.BackColor = x));
        p.Children.Add(ColorRow("文字色", () => v.TextColor, x => v.TextColor = x));
        p.Children.Add(ColorRow("枠の色", () => v.BorderColor, x => v.BorderColor = x));

        p.Children.Add(Section("ツールチップ"));
        p.Children.Add(Combo("表示内容", new[] { "タイトル・内容・日時", "内容のみ", "表示しない" }, () => v.ToolTip, x => v.ToolTip = x));
        return p;
    }

    private UIElement ColorRow(string label, Func<int> get, Action<int> set)
    {
        int value = get();
        var swatch = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray),
            Background = new SolidColorBrush(PopupVisual.ToColor(value)),
        };
        var picker = new ColorPicker { Color = PopupVisual.ToColor(value), IsAlphaEnabled = false, IsMoreButtonVisible = true };
        picker.ColorChanged += (_, e) =>
        {
            value = (e.NewColor.R << 16) | (e.NewColor.G << 8) | e.NewColor.B;
            swatch.Background = new SolidColorBrush(e.NewColor);
        };
        var button = new DropDownButton { Content = label, MinWidth = 120, Flyout = new Flyout { Content = picker } };
        _apply.Add(() => set(value));
        var p = Row(swatch, button);
        p.VerticalAlignment = VerticalAlignment.Center;
        return p;
    }

    private static readonly string[] MethodItems = { "キー送信 (標準)", "キー送信 (Charu2Pro 互換)", "メッセージ送信" };
    private static readonly string[] MatchItems = { "前方一致", "後方一致", "含む", "完全一致" };

    private UIElement BuildKeys()
    {
        var k = _s.Keys;
        var p = Panel();
        p.Children.Add(Section("標準のコピー・貼り付けキー"));
        p.Children.Add(KeyEditor(k.Default));
        p.Children.Add(Number("履歴に記録する最大サイズ", () => k.HistoryLimit, x => k.HistoryLimit = x, -1, 1000000, "KB, -1 で無制限"));

        p.Children.Add(Section("アプリごとのキー設定"));
        p.Children.Add(Note("ウィンドウタイトルが一致したアプリでは、こちらのキー設定で貼り付けます。"));
        var list = new ListView { SelectionMode = ListViewSelectionMode.Single, Height = 160, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray) };
        var items = k.AppKeys.Select(a => a.Clone()).ToList();
        _apply.Add(() => k.AppKeys = items);
        void Reload(int select)
        {
            list.Items.Clear();
            foreach (var a in items)
            {
                list.Items.Add($"{a.Title}  ({MatchItems[Math.Clamp((int)a.Match, 0, 3)]})  貼り付け {new HotKeySpec(a.Key.PasteMod, (int)a.Key.PasteVk, false)}");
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
            var title = new TextBox { Header = "ウィンドウタイトル", Text = a.Title, Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
            var match = new ComboBox { Header = "一致方法", MinWidth = 140 };
            foreach (var m in MatchItems)
            {
                match.Items.Add(m);
            }
            match.SelectedIndex = Math.Clamp((int)a.Match, 0, 3);
            var limit = new NumberBox { Header = "履歴最大 (KB, -1 無制限)", Value = a.HistoryLimit, Minimum = -1, Width = 200, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            var before = _apply.Count;
            var keyEditor = KeyEditor(a.Key);
            // KeyEditor が _apply に登録した処理はこの編集欄専用に移す
            var added = _apply.Skip(before).ToList();
            _apply.RemoveRange(before, _apply.Count - before);
            applyEditor.Add(() =>
            {
                a.Title = title.Text;
                a.Match = (TitleMatch)Math.Max(match.SelectedIndex, 0);
                a.HistoryLimit = double.IsNaN(limit.Value) ? -1 : (int)limit.Value;
                foreach (var x in added)
                {
                    x();
                }
            });
            var save = new Button { Content = "この内容で更新" };
            save.Click += (_, _) =>
            {
                foreach (var x in applyEditor)
                {
                    x();
                }
                Reload(i);
            };
            var panel = new StackPanel { Spacing = 8, Padding = new Thickness(12), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray), CornerRadius = new CornerRadius(4) };
            panel.Children.Add(Row(title, match));
            panel.Children.Add(keyEditor);
            panel.Children.Add(limit);
            panel.Children.Add(save);
            editorHost.Content = panel;
        }
        list.SelectionChanged += (_, _) => Edit(list.SelectedIndex);
        // OK 時に編集中の内容も反映
        _apply.Insert(0, () =>
        {
            foreach (var x in applyEditor)
            {
                x();
            }
        });

        var add = new Button { Content = "追加" };
        add.Click += (_, _) =>
        {
            items.Add(new AppKeySetting { Title = "新しいアプリ", Match = TitleMatch.Include });
            Reload(items.Count - 1);
        };
        var del = new Button { Content = "削除" };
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
        p.Children.Add(list);
        p.Children.Add(Row(add, del));
        p.Children.Add(editorHost);
        return p;
    }

    private UIElement KeyEditor(CopyPasteKey key)
    {
        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(Combo("送信方法", MethodItems, () => (int)key.Method, v => key.Method = (KeySendMethod)v));
        p.Children.Add(Row(
            HotKey("コピーキー", () => (key.CopyMod, key.CopyVk), (m, v) => { key.CopyMod = m; key.CopyVk = v; }),
            HotKey("貼り付けキー", () => (key.PasteMod, key.PasteVk), (m, v) => { key.PasteMod = m; key.PasteVk = v; })));
        p.Children.Add(Row(
            Number("コピー待ち", () => key.CopyWait, v => key.CopyWait = v, 0, 10000, "ms"),
            Number("貼り付け待ち", () => key.PasteWait, v => key.PasteWait = v, 0, 10000, "ms")));
        p.Children.Add(Row(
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
