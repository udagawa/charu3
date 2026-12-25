using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Charu4.Core.Data;

namespace Charu4.Views;

/// <summary>ツリーに出す項目の多色のアイコン (14x14)。明るい背景・暗い背景のどちらでも同じ絵を使う。</summary>
public static class ItemIcons
{
    private const double Size = 14;

    private static readonly Dictionary<IconKind, ImageSource> Images = new()
    {
        [IconKind.Default] = Draw(Page),
        [IconKind.Image] = Draw(Photo),
        [IconKind.Date] = Draw(Calendar),
        [IconKind.Exe] = Draw(Play),
        [IconKind.Relate] = Draw(OpenFolder),
        [IconKind.Select] = Draw(SelectedText),
        [IconKind.Clip] = Draw(Clipboard),
        [IconKind.Plugin] = Draw(Puzzle),
        [IconKind.Key] = Draw(KeyCap),
        [IconKind.CSharp] = Draw(CSharp),
    };

    /// <summary>種類のアイコン。知らない種類は普通の書類。</summary>
    public static ImageSource For(IconKind icon) => Images.GetValueOrDefault(icon, Images[IconKind.Default]);

    private static void Page(DrawingContext dc)
    {
        const string body = "M2,0.9 H8.4 L12,4.5 V13.1 H2 Z";
        Fill(dc, 0xffffff, body);
        Stroke(dc, 0x7d8fa8, 0.9, body);
        Fill(dc, 0x5b9be6, "M8.4,0.9 V4.5 H12 Z");
        Stroke(dc, 0x8a99ad, 1, "M4,6.4 H10 M4,8.6 H10 M4,10.8 H8");
    }

    private static void Photo(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Brush(0x8ccbf5), null, new Rect(0.6, 1.6, 12.8, 10.8), 1.2, 1.2);
        dc.DrawEllipse(Brush(0xffd23f), null, new Point(10, 4.4), 1.4, 1.4);
        Fill(dc, 0x3e9b57, "M0.6,11.2 L4.6,6 L7.4,9.6 L9,7.8 L13.4,12 A1,1 0 0 1 12.4,12.4 H1.8 A1.2,1.2 0 0 1 0.6,11.2 Z");
    }

    private static void Calendar(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Brushes.White, Line(0x8a8f98, 0.8), new Rect(1.2, 2.2, 11.6, 10.8), 1.5, 1.5);
        Fill(dc, 0xe23b3b, "M0.8,5.4 V3.3 A1.5,1.5 0 0 1 2.3,1.8 H11.7 A1.5,1.5 0 0 1 13.2,3.3 V5.4 Z");
        Stroke(dc, 0x555555, 1.2, "M4,0.5 V3 M10,0.5 V3");
        Stroke(dc, 0x444444, 1.4, "M3.4,8 H5 M6.2,8 H7.8 M9,8 H10.6 M3.4,10.8 H5 M6.2,10.8 H7.8");
    }

    private static void Play(DrawingContext dc)
    {
        dc.DrawEllipse(Brush(0x2fa84f), null, new Point(7, 7), 6.5, 6.5);
        Fill(dc, 0xffffff, "M5.2,3.6 L10.8,7 L5.2,10.4 Z");
    }

    private static void OpenFolder(DrawingContext dc)
    {
        Fill(dc, 0xe5a823, "M0.6,12.2 V2.6 H5 L6.4,4.2 H12.4 V12.2 Z");
        Fill(dc, 0xffd569, "M0.6,12.2 L2.6,6 H13.8 L12,12.2 Z");
        Stroke(dc, 0x1f5fb0, 1.4, "M5.6,11 L9.6,7.4 M6.8,7.2 H9.9 V10.2");
    }

    private static void SelectedText(DrawingContext dc)
    {
        dc.DrawRectangle(Brush(0x2f7bdc), null, new Rect(0, 1.5, 14, 11));
        Text(dc, "ab", 10.5);
    }

    private static void Clipboard(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Brush(0xb5773a), null, new Rect(1.2, 1.6, 11.6, 12), 1.3, 1.3);
        dc.DrawRectangle(Brushes.White, null, new Rect(2.8, 3.4, 8.4, 8.8));
        dc.DrawRoundedRectangle(Brush(0x6b7280), null, new Rect(4.4, 0.4, 5.2, 3), 0.8, 0.8);
        Stroke(dc, 0x8a8f98, 0.9, "M4.2,6 H9.8 M4.2,8 H9.8 M4.2,10 H8");
    }

    private static void Puzzle(DrawingContext dc)
    {
        Fill(dc, 0xd24c94, "M1,4 H4.2 C3.4,1 8,1 7.2,4 H10.4 V7 C13.8,6.2 13.8,10.8 10.4,10 V13.2 H1 V10 C3.8,10.6 3.8,6.4 1,7 Z");
    }

    private static void KeyCap(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Brush(0x7b8494), null, new Rect(0.6, 0.8, 12.8, 12.6), 2, 2);
        dc.DrawRoundedRectangle(Brush(0xf4f5f7), null, new Rect(2.2, 1.4, 9.6, 9.2), 1.4, 1.4);
        Stroke(dc, 0x333333, 1.3, "M5,3.2 V9 M9,3.2 L5.2,6.4 L9.2,9");
    }

    private static void CSharp(DrawingContext dc)
    {
        Fill(dc, 0x7b3fb5, "M7,0.4 L12.9,3.7 V10.3 L7,13.6 L1.1,10.3 V3.7 Z");
        Text(dc, "C#", 7.6);
    }

    private static DrawingImage Draw(Action<DrawingContext> draw)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            // 絵の大きさによらず 14x14 にそろえる
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Size, Size));
            draw(dc);
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static SolidColorBrush Brush(int rgb)
    {
        return new SolidColorBrush(PopupVisual.ToColor(rgb));
    }

    private static Pen Line(int rgb, double thickness)
    {
        return new Pen(Brush(rgb), thickness);
    }

    private static void Fill(DrawingContext dc, int rgb, string path)
    {
        dc.DrawGeometry(Brush(rgb), null, Geometry.Parse(path));
    }

    private static void Stroke(DrawingContext dc, int rgb, double thickness, string path)
    {
        dc.DrawGeometry(null, Line(rgb, thickness), Geometry.Parse(path));
    }

    /// <summary>白い文字を中央に描く。</summary>
    private static void Text(DrawingContext dc, string text, double size)
    {
        var face = new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var geometry = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1)
            .BuildGeometry(new Point(0, 0));
        var b = geometry.Bounds;
        dc.PushTransform(new TranslateTransform((Size - b.Width) / 2 - b.X, (Size - b.Height) / 2 - b.Y));
        dc.DrawGeometry(Brushes.White, null, geometry);
        dc.Pop();
    }
}
