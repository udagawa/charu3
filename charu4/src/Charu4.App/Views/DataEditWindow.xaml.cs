using System.Windows;
using System.Windows.Controls;
using Charu4.Core.Data;
using Charu4.Core.Macro;
using Charu4.Core.Settings;
using Charu4.Interop;

namespace Charu4.Views;

/// <summary>データ追加・編集ダイアログ (旧 CAddDialog / CEditDialog)。</summary>
public sealed partial class DataEditWindow : Window
{
    private readonly AppController _app;
    private readonly DataItem? _item;       // 編集対象 (追加時は null)
    private readonly DataItem? _anchor;
    private readonly bool _asChild;
    private readonly Action<DataItem?> _done;
    private bool _finished;
    private bool _iconTouched;

    private static readonly (string Name, IconKind? Icon)[] Icons =
    {
        ("アイコン: 自動", null), ("ロック項目", IconKind.Default), ("日付 時間系", IconKind.Date), ("ファイル実行", IconKind.Exe),
        ("関連付け実行", IconKind.Relate), ("文字列選択", IconKind.Select), ("クリップボード", IconKind.Clip),
        ("キー押下", IconKind.Key), ("C# マクロ", IconKind.CSharp),
    };

    /// <param name="item">編集する項目。null なら追加。</param>
    internal DataEditWindow(AppController app, DataItem? item, DataItem? anchor, bool asChild, Action<DataItem?> done)
    {
        _app = app;
        _item = item;
        _anchor = anchor;
        _asChild = asChild;
        _done = done;
        InitializeComponent();
        LineEditKeys.Attach(DataBox);
        Closed += (_, _) => Finish(null);

        // 先頭の項目は説明 (選べない)。テンプレートが選ばれたら挿入して先頭に戻す
        MacroTemplateCombo.Items.Add(new ComboBoxItem { Content = "マクロを挿入", IsEnabled = false });
        foreach (var t in app.Settings.MacroTemplates)
        {
            MacroTemplateCombo.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t });
        }
        // 組み込みプラグイン (旧 DLL プラグインの C# 移植版) と plugins\*.csx
        foreach (var p in Core.Plugins.PluginRegistry.MacroPlugins)
        {
            var t = new MacroTemplate($"プラグイン: {p.Name}", MacroTemplateTarget.Data, $"<charuMACRO>$PLUG-IN<{p.DllNames[0]},>$PLUG-IN</charuMACRO>");
            MacroTemplateCombo.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t, ToolTip = p.Description });
        }
        foreach (var dir in app.PluginSearchDirectories().Select(d => Path.Combine(d, "plugins")).Where(Directory.Exists))
        {
            foreach (var csx in Directory.EnumerateFiles(dir, "*.csx").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileNameWithoutExtension(csx);
                var t = new MacroTemplate($"C# プラグイン: {name}", MacroTemplateTarget.Data, $"<charuMACRO>$PLUG-IN<{name}.csx,>$PLUG-IN</charuMACRO>");
                MacroTemplateCombo.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t });
            }
        }
        MacroTemplateCombo.SelectedIndex = 0;
        foreach (var (name, _) in Icons)
        {
            IconCombo.Items.Add(name);
        }
        IconCombo.SelectedIndex = 0;
        IconCombo.SelectionChanged += (_, _) => _iconTouched = true;

        bool isFolder = item?.IsFolder == true;
        Placeholder.Set(TitleBox, "空欄ならテキストから自動生成");
        if (item is null)
        {
            KindCombo.Items.Add("ロック項目");
            KindCombo.Items.Add("ワンタイム項目");
            KindCombo.SelectedIndex = 0;
            HistoryCheck.Visibility = Visibility.Collapsed;
            OkButton.Content = "追加";
        }
        else if (isFolder)
        {
            KindCombo.Visibility = Visibility.Collapsed;
            IconCombo.Visibility = Visibility.Collapsed;
            HistoryCheck.IsChecked = item.IsHistoryFolder;
            DataBox.IsEnabled = false;
            MacroTemplateCombo.IsEnabled = false;
            PasteFileButton.IsEnabled = false;
            ValidateButton.IsEnabled = false;
            Placeholder.Set(TitleBox, "");
        }
        else
        {
            KindCombo.Items.Add("ロック項目");
            KindCombo.Items.Add("ワンタイム項目");
            KindCombo.SelectedIndex = item.IsOneTime ? 1 : 0;
            HistoryCheck.Visibility = Visibility.Collapsed;
            int idx = Array.FindIndex(Icons, i => i.Icon == item.Icon);
            IconCombo.SelectedIndex = idx < 0 ? 0 : idx;
            _iconTouched = item.Icon != DataTree.DecideIcon(item.Data);
            if (item.IsImage)
            {
                // 画像の項目 (I7): 本文・アイコン・マクロ挿入は使わない
                IconCombo.IsEnabled = false;
                DataBox.IsEnabled = false;
                Placeholder.Set(DataBox, "(画像のため本文は編集できません)");
                MacroTemplateCombo.IsEnabled = false;
                PasteFileButton.IsEnabled = false;
                ValidateButton.IsEnabled = false;
            }
        }
        if (item is not null)
        {
            TitleBox.Text = item.Title;
            DataBox.Text = item.Data;
            MacroBox.Text = item.Macro;
            InfoText.Text = item.Created == DateTime.MinValue ? "" : $"作成 {item.Created:yyyy/MM/dd HH:mm}  更新 {item.Updated:yyyy/MM/dd HH:mm}  ID {item.Id}";
        }
        FillDataMacroTemplates(isFolder, item?.IsHistoryFolder == true);
        HistoryCheck.Checked += (_, _) =>
        {
            FillDataMacroTemplates(true, true);
            UpdateMacroWarnings();
        };
        HistoryCheck.Unchecked += (_, _) =>
        {
            FillDataMacroTemplates(true, false);
            UpdateMacroWarnings();
        };
        UpdateMacroWarnings();
        UpdateValidateButton();

        WindowHelper.ShowDialog(this, item is null ? "データの追加" : isFolder ? "フォルダのプロパティ" : "プロパティ", 680, 600);
        if (isFolder)
        {
            TitleBox.Focus();
        }
        else
        {
            DataBox.Focus();
        }
    }

    private void FillDataMacroTemplates(bool isFolder, bool isHistory)
    {
        DataMacroCombo.Items.Clear();
        DataMacroCombo.Items.Add(new ComboBoxItem { Content = "拡張マクロを挿入", IsEnabled = false });
        foreach (var t in _app.Settings.DataMacroTemplates)
        {
            bool ok = t.Target switch
            {
                MacroTemplateTarget.All => true,
                MacroTemplateTarget.Data => !isFolder,
                MacroTemplateTarget.Folder => isFolder,
                MacroTemplateTarget.HistoryFolder => isHistory,
                _ => true,
            };
            if (ok)
            {
                DataMacroCombo.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t });
            }
        }
        DataMacroCombo.SelectedIndex = 0;
    }

    private static void InsertAtCaret(TextBox box, string text)
    {
        int pos = box.SelectionStart;
        int len = box.SelectionLength;
        box.Text = box.Text.Remove(pos, len).Insert(pos, text);
        box.SelectionStart = pos + text.Length;
        box.Focus();
    }

    private void MacroTemplateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MacroTemplateCombo.SelectedItem is ComboBoxItem { Tag: MacroTemplate t })
        {
            InsertAtCaret(DataBox, t.Text);
            MacroTemplateCombo.SelectedIndex = 0;
        }
    }

    private void DataMacroCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataMacroCombo.SelectedItem is ComboBoxItem { Tag: MacroTemplate t })
        {
            var text = MacroBox.Text;
            if (text.Length > 0 && !text.EndsWith('\r') && !text.EndsWith('\n'))
            {
                text += "\r\n";
            }
            MacroBox.Text = text + t.Text;
            MacroBox.SelectionStart = MacroBox.Text.Length;
            MacroBox.Focus();
            DataMacroCombo.SelectedIndex = 0;
        }
    }

    // ---- 拡張マクロの検査 (I13) ----

    private OptionTarget MacroTarget()
    {
        if (_item?.IsFolder != true)
        {
            return OptionTarget.Data;
        }
        return HistoryCheck.IsChecked == true ? OptionTarget.HistoryFolder : OptionTarget.Folder;
    }

    private List<string> UpdateMacroWarnings()
    {
        var warnings = DataOptionValidator.Validate(MacroBox.Text, MacroTarget());
        MacroWarnings.Text = string.Join("\n", warnings);
        MacroWarnings.Visibility = warnings.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        return warnings;
    }

    private void MacroBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateMacroWarnings();
    }

    private void PasteFileButton_Click(object sender, RoutedEventArgs e)
    {
        var path = Win32Dialogs.OpenFile("すべてのファイル (*.*)|*.*", null, "ファイル名を貼り付け", WindowHelper.Hwnd(this));
        if (path is not null)
        {
            InsertAtCaret(DataBox, path);
        }
    }

    private void DataBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateValidateButton();
    }

    private void UpdateValidateButton()
    {
        ValidateButton.Visibility = DataBox.Text.Contains(MacroEngine.CsStart, StringComparison.Ordinal)
            ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>&lt;charuCS&gt; ブロックをコンパイルしてエラーを表示。</summary>
    private void ValidateButton_Click(object sender, RoutedEventArgs e)
    {
        var errors = new List<string>();
        var text = DataBox.Text;
        int pos = 0, n = 0;
        while (true)
        {
            int st = text.IndexOf(MacroEngine.CsStart, pos, StringComparison.Ordinal);
            if (st < 0)
            {
                break;
            }
            n++;
            int cs = st + MacroEngine.CsStart.Length;
            int en = text.IndexOf(MacroEngine.CsEnd, cs, StringComparison.Ordinal);
            var code = en < 0 ? text[cs..] : text[cs..en];
            foreach (var err in _app.CSharp.Validate(code))
            {
                errors.Add($"[ブロック {n}] {err}");
            }
            pos = en < 0 ? text.Length : en + MacroEngine.CsEnd.Length;
        }
        var msg = errors.Count == 0 ? $"C# マクロ {n} 個: エラーはありません。" : string.Join("\n", errors);
        Win32Dialogs.Show(msg, errors.Count == 0 ? Win32Dialogs.MB_ICONINFORMATION : Win32Dialogs.MB_ICONWARNING, WindowHelper.Hwnd(this));
    }

    private IconKind DecideIcon(string data)
    {
        var sel = Icons[Math.Max(IconCombo.SelectedIndex, 0)].Icon;
        return sel is { } fixedIcon && _iconTouched ? fixedIcon : DataTree.DecideIcon(data);
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var warnings = UpdateMacroWarnings();
        if (warnings.Count > 0 && !Win32Dialogs.Confirm(
            "拡張マクロに問題があります。このまま保存しますか?\n\n" + string.Join("\n", warnings), WindowHelper.Hwnd(this)))
        {
            MacroBox.Focus();
            return;
        }
        var tree = _app.Tree;
        var data = DataBox.Text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        var macro = MacroBox.Text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        if (_item is null)
        {
            if (data.Length == 0 && TitleBox.Text.Length == 0)
            {
                Win32Dialogs.Show("テキストを入力してください。", Win32Dialogs.MB_ICONWARNING, WindowHelper.Hwnd(this));
                return;
            }
            var added = tree.Add(new DataItem
            {
                Kind = KindCombo.SelectedIndex == 1 ? DataKind.OneTime : DataKind.Lock,
                Title = TitleBox.Text,
                Data = data,
                Macro = macro,
                Icon = DecideIcon(data),
            }, _anchor, _asChild);
            Finish(added);
        }
        else
        {
            tree.Edit(_item, i =>
            {
                i.Title = TitleBox.Text.Length > 0 ? TitleBox.Text : i.IsImage ? i.Title : DataTree.MakeTitle(data);
                i.Macro = macro;
                if (i.IsFolder)
                {
                    var open = i.Kind & DataKind.FolderOpen;
                    i.Kind = (HistoryCheck.IsChecked == true ? DataKind.History : DataKind.Folder) | open;
                }
                else if (i.IsImage)
                {
                    i.Kind = KindCombo.SelectedIndex == 1 ? DataKind.OneTime : DataKind.Lock;
                }
                else
                {
                    i.Data = data;
                    i.Kind = KindCombo.SelectedIndex == 1 ? DataKind.OneTime : DataKind.Lock;
                    i.Icon = DecideIcon(data);
                }
            });
            Finish(_item);
        }
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Finish(DataItem? result)
    {
        if (_finished)
        {
            return;
        }
        _finished = true;
        if (result is not null)
        {
            _app.NotifyTreeEdited();
        }
        _done(result);
    }
}
