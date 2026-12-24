using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Charu4.Core.Data;
using Charu4.Core.Settings;

namespace Charu4.Views;

/// <summary>ポップアップの見た目 (ビジュアル設定から生成、全ノード共有)。</summary>
public sealed class PopupVisual
{
    public FontFamily Font { get; init; } = new("Yu Gothic UI");
    public double FontSize { get; init; } = 13;
    public Brush Text { get; init; } = Brushes.Black;
    public Brush Back { get; init; } = Brushes.White;
    public Brush Border { get; init; } = Brushes.Orange;
    public Brush OneTime { get; init; } = Brushes.SteelBlue;
    public Brush Folder { get; init; } = Brushes.Goldenrod;

    public static Color ToColor(int rgb)
    {
        return Color.FromRgb((byte)((rgb >> 16) & 0xff), (byte)((rgb >> 8) & 0xff), (byte)(rgb & 0xff));
    }

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    internal static PopupVisual From(VisualSettings v)
    {
        return new PopupVisual
        {
            Font = new FontFamily(string.IsNullOrWhiteSpace(v.FontName) ? "Yu Gothic UI" : v.FontName),
            // 旧設定は 1/10 pt。WPF は DIP (= 1/96 inch) なので pt * 96/72
            FontSize = Math.Clamp(v.FontSize / 10.0 * 96.0 / 72.0, 8, 48),
            Text = Frozen(ToColor(v.TextColor)),
            Back = Frozen(ToColor(v.BackColor)),
            Border = Frozen(ToColor(v.BorderColor)),
        };
    }
}

/// <summary>ドラッグ中のドロップ位置 (項目の前・後・フォルダの中)。</summary>
public enum DropHint
{
    None,
    Before,
    After,
    Into,
}

/// <summary>ツリーの 1 ノード。</summary>
public sealed class NodeViewModel : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool _isChecked;
    private bool _isSelected;
    private bool _checkMode;
    private DropHint _dropHint;

    internal NodeViewModel(DataItem item, NodeViewModel? parent, PopupVisual visual)
    {
        Item = item;
        Parent = parent;
        Visual = visual;
        _isExpanded = item.IsFolder && item.IsOpen;
    }

    public DataItem Item { get; }
    public NodeViewModel? Parent { get; }
    public PopupVisual Visual { get; }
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

    /// <summary>TreeViewItem.IsSelected と双方向バインド (WPF の TreeView は SelectedItem を設定できないため)。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                Notify();
            }
        }
    }

    /// <summary>ドラッグ中のドロップ位置の表示。</summary>
    public DropHint DropHint
    {
        get => _dropHint;
        set
        {
            if (_dropHint != value)
            {
                _dropHint = value;
                Notify();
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

    /// <summary>ワンタイム項目の印 (点線の書類) の表示。貼り付けると消える項目だけ見分けられるようにする。</summary>
    public Visibility OneTimeMarkVisibility => Item.IsOneTime ? Visibility.Visible : Visibility.Collapsed;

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
                return ""; // 点線の書類 (フォントに無いので PopupWindow.xaml で描く)
            }
            return Item.Icon switch
            {
                IconKind.Date => "",    // Calendar
                IconKind.Exe => "",     // CommandPrompt
                IconKind.Relate => "",  // OpenFile
                IconKind.Select => "",  // SelectAll
                IconKind.Clip => "",    // Paste
                IconKind.Plugin => "",  // Puzzle
                IconKind.Image => "",   // Photo
                IconKind.Key => "",     // Keyboard
                IconKind.CSharp => "",  // Code
                _ => "",                // Page
            };
        }
    }

    /// <summary>ツールチップ (旧 changeTipString): タイトル + 本文 + 拡張マクロ + 日時。</summary>
    public object? ToolTip
    {
        get
        {
            if (Item.IsFolder && Item.Macro.Length == 0)
            {
                return null;
            }
            if (Item.IsImage)
            {
                return ImageToolTip();
            }
            var sb = new System.Text.StringBuilder();
            sb.Append("■ ").Append(Item.Title.Length > 1024 ? Item.Title[..1024] : Item.Title).Append("\n\n");
            var data = Item.Data.Replace("\t", "").Trim();
            sb.Append(data.Length > 512 ? data[..511] + "…" : data);
            if (Item.Macro.Length > 0)
            {
                sb.Append("\n\n■ 拡張マクロ\n  ").Append(Item.Macro.Replace("\n", "\n  "));
            }
            if (Item.Created != DateTime.MinValue)
            {
                sb.Append($"\n\n作成 {Item.Created:yyyy/MM/dd HH:mm:ss}\n更新 {Item.Updated:yyyy/MM/dd HH:mm:ss}");
            }
            return sb.ToString();
        }
    }

    /// <summary>画像項目のツールチップ: 縮小表示 + タイトル・日時。</summary>
    private object ImageToolTip()
    {
        var panel = new StackPanel();
        var image = new Image { MaxWidth = 320, MaxHeight = 320, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 0, 6) };
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(Item.Image!);
            bmp.EndInit();
            bmp.Freeze();
            image.Source = bmp;
        }
        catch (Exception)
        {
            // 壊れた画像は表示しない
        }
        panel.Children.Add(image);
        var text = Item.Title;
        if (Item.Created != DateTime.MinValue)
        {
            text += $"\n作成 {Item.Created:yyyy/MM/dd HH:mm:ss}";
        }
        panel.Children.Add(new TextBlock { Text = text });
        return panel;
    }

    /// <summary>タイトル・アイコン等の再描画。</summary>
    public void Refresh()
    {
        Notify(nameof(Title));
        Notify(nameof(Glyph));
        Notify(nameof(IconBrush));
        Notify(nameof(OneTimeMarkVisibility));
        Notify(nameof(ToolTip));
    }
}
