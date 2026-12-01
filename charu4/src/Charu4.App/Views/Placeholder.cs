using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Charu4.Views;

/// <summary>TextBox が空のときに薄い文字で説明を出す (WPF の TextBox には PlaceholderText がない)。</summary>
internal static class Placeholder
{
    private static readonly DependencyProperty AdornerProperty =
        DependencyProperty.RegisterAttached("PlaceholderAdorner", typeof(TextAdorner), typeof(Placeholder));

    public static void Set(TextBox box, string text)
    {
        if (box.GetValue(AdornerProperty) is TextAdorner existing)
        {
            existing.Text = text;
            existing.InvalidateVisual();
            return;
        }
        var adorner = new TextAdorner(box) { Text = text };
        box.SetValue(AdornerProperty, adorner);
        void Attach()
        {
            if (VisualTreeHelper.GetParent(adorner) is null)
            {
                AdornerLayer.GetAdornerLayer(box)?.Add(adorner);
            }
        }
        if (box.IsLoaded)
        {
            Attach();
        }
        box.Loaded += (_, _) => Attach();
        box.TextChanged += (_, _) => adorner.InvalidateVisual();
        box.IsEnabledChanged += (_, _) => adorner.InvalidateVisual();
    }

    private sealed class TextAdorner : Adorner
    {
        private readonly TextBox _box;

        public TextAdorner(TextBox box)
            : base(box)
        {
            _box = box;
            IsHitTestVisible = false;
        }

        public string Text { get; set; } = "";

        protected override void OnRender(DrawingContext dc)
        {
            if (_box.Text.Length > 0 || Text.Length == 0)
            {
                return;
            }
            var brush = _box.Foreground.CloneCurrentValue();
            brush.Opacity = 0.5;
            var ft = new FormattedText(Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(_box.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                _box.FontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
            {
                MaxTextWidth = Math.Max(1, _box.ActualWidth - _box.Padding.Left - _box.Padding.Right - 8),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
            };
            double x = _box.BorderThickness.Left + _box.Padding.Left + 2;
            double y = _box.AcceptsReturn
                ? _box.BorderThickness.Top + _box.Padding.Top
                : (_box.ActualHeight - ft.Height) / 2;
            dc.DrawText(ft, new Point(x, y));
        }
    }
}
