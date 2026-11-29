using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Charu4.Core.Data;
using Charu4.Core.Settings;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Charu4.Views;

/// <summary>ポップアップの見た目 (ビジュアル設定から生成、全ノード共有)。</summary>
public sealed class PopupVisual
{
    public FontFamily Font { get; init; } = new("Yu Gothic UI");
    public double FontSize { get; init; } = 13;
    public Brush Text { get; init; } = new SolidColorBrush(Colors.Black);
    public Brush Back { get; init; } = new SolidColorBrush(Colors.White);
    public Brush Border { get; init; } = new SolidColorBrush(Colors.Orange);
    public Brush OneTime { get; init; } = new SolidColorBrush(Colors.SteelBlue);
    public Brush Folder { get; init; } = new SolidColorBrush(Colors.Goldenrod);

    public static Windows.UI.Color ToColor(int rgb)
    {
        return Windows.UI.Color.FromArgb(255, (byte)((rgb >> 16) & 0xff), (byte)((rgb >> 8) & 0xff), (byte)(rgb & 0xff));
    }

    internal static PopupVisual From(VisualSettings v)
    {
        return new PopupVisual
        {
            Font = new FontFamily(string.IsNullOrWhiteSpace(v.FontName) ? "Yu Gothic UI" : v.FontName),
            // 旧設定は 1/10 pt。WinUI は DIP (= 1/96 inch) なので pt * 96/72
            FontSize = Math.Clamp(v.FontSize / 10.0 * 96.0 / 72.0, 8, 48),
            Text = new SolidColorBrush(ToColor(v.TextColor)),
            Back = new SolidColorBrush(ToColor(v.BackColor)),
            Border = new SolidColorBrush(ToColor(v.BorderColor)),
        };
    }
}

/// <summary>ツリーの 1 ノード。</summary>
public sealed class NodeViewModel : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool _isChecked;
    private bool _checkMode;

    internal NodeViewModel(DataItem item, NodeViewModel? parent, PopupVisual visual, int toolTipMode)
    {
        Item = item;
        Parent = parent;
        Visual = visual;
        ToolTipMode = toolTipMode;
        _isExpanded = item.IsFolder && item.IsOpen;
    }

    public DataItem Item { get; }
    public NodeViewModel? Parent { get; }
    public PopupVisual Visual { get; }
    private int ToolTipMode { get; }
    public ObservableCollection<NodeViewModel> Children { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Notify([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public string Title => Item.Title;
    public bool IsFolder => Item.IsFolder;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                if (Item.IsFolder)
                {
                    Item.IsOpen = value;
                }
                Notify();
                Notify(nameof(Glyph));
            }
        }
    }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked != value)
            {
                _isChecked = value;
                Notify();
            }
        }
    }

    public bool CheckMode
    {
        get => _checkMode;
        set
        {
            if (_checkMode != value)
            {
                _checkMode = value;
                Notify();
                Notify(nameof(CheckVisibility));
            }
        }
    }

    public Visibility CheckVisibility => _checkMode ? Visibility.Visible : Visibility.Collapsed;

    public FontFamily Font => Visual.Font;
    public double FontSize => Visual.FontSize;
    public Brush TextBrush => Visual.Text;

    public Brush IconBrush => Item.IsFolder ? Visual.Folder : Item.IsOneTime ? Visual.OneTime : Visual.Text;

    /// <summary>Segoe Fluent Icons のグリフ。</summary>
    public string Glyph
    {
        get
        {
            if (Item.IsHistoryFolder)
            {
                return ""; // History
            }
            if (Item.IsFolder)
            {
                return IsExpanded ? "" : ""; // FolderOpen / Folder
            }
            if (Item.IsOneTime)
            {
                return ""; // Page
            }
            return Item.Icon switch
            {
                IconKind.Date => "",    // Calendar
                IconKind.Exe => "",     // CommandPrompt
                IconKind.Relate => "",  // OpenFile
                IconKind.Select => "",  // SelectAll
                IconKind.Clip => "",    // Paste
                IconKind.Plugin => "",  // Puzzle
                IconKind.Image => "\uE8B9",  // Photo
                IconKind.Key => "",     // Keyboard
                IconKind.CSharp => "",  // Code
                _ => "",                // Lock
            };
        }
    }

    /// <summary>ツールチップ (旧 changeTipString)。0:タイトル+本文+日時 1:本文 2:なし。</summary>
    public object? ToolTip
    {
        get
        {
            if (ToolTipMode == 2 || Item.IsFolder && Item.Macro.Length == 0)
            {
                return null;
            }
            if (Item.IsImage)
            {
                return ImageToolTip();
            }
            var sb = new System.Text.StringBuilder();
            if (ToolTipMode == 0)
            {
                sb.Append("■ ").Append(Item.Title.Length > 1024 ? Item.Title[..1024] : Item.Title).Append("\n\n");
            }
            var data = Item.Data.Replace("\t", "").Trim();
            sb.Append(data.Length > 512 ? data[..511] + "…" : data);
            if (Item.Macro.Length > 0)
            {
                sb.Append("\n\n■ 拡張マクロ\n  ").Append(Item.Macro.Replace("\n", "\n  "));
            }
            if (ToolTipMode == 0 && Item.Created != DateTime.MinValue)
            {
                sb.Append($"\n\n作成 {Item.Created:yyyy/MM/dd HH:mm:ss}\n更新 {Item.Updated:yyyy/MM/dd HH:mm:ss}");
            }
            return sb.ToString();
        }
    }

    /// <summary>画像項目のツールチップ: 縮小表示 + タイトル・日時。画像の読み込みは表示されたときに行う。</summary>
    private object ImageToolTip()
    {
        var panel = new Microsoft.UI.Xaml.Controls.StackPanel { Spacing = 6 };
        var image = new Microsoft.UI.Xaml.Controls.Image { MaxWidth = 320, MaxHeight = 320, Stretch = Stretch.Uniform };
        var png = Item.Image!;
        image.Loaded += async (_, _) =>
        {
            if (image.Source is not null)
            {
                return;
            }
            try
            {
                var bmp = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
                using var ms = new MemoryStream(png);
                await bmp.SetSourceAsync(System.IO.WindowsRuntimeStreamExtensions.AsRandomAccessStream(ms));
                image.Source = bmp;
            }
            catch (Exception)
            {
                // 壊れた画像は表示しない
            }
        };
        panel.Children.Add(image);
        if (ToolTipMode == 0)
        {
            var text = Item.Title;
            if (Item.Created != DateTime.MinValue)
            {
                text += $"\n作成 {Item.Created:yyyy/MM/dd HH:mm:ss}";
            }
            panel.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock { Text = text });
        }
        return panel;
    }

    /// <summary>タイトル・アイコン等の再描画。</summary>
    public void Refresh()
    {
        Notify(nameof(Title));
        Notify(nameof(Glyph));
        Notify(nameof(IconBrush));
        Notify(nameof(ToolTip));
    }
}
