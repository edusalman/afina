using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Afina.App.Controls;

/// <summary>Frame times over the capture. Lower is better; spikes are stutters.</summary>
public sealed class FrameTimeChart : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(double[]), typeof(FrameTimeChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public double[]? Values
    {
        get => (double[]?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    private static readonly Brush LineBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x97)));
    private static readonly Brush FillBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x22, 0x3D, 0xDC, 0x97)));
    private static readonly Pen GridPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 1) { DashStyle = DashStyles.Dash });
    private static readonly Brush LabelBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6B, 0x73, 0x80)));
    private static readonly (double Ms, string Label)[] Marks = [(1000 / 240d, "240 FPS"), (1000 / 144d, "144 FPS"), (1000 / 60d, "60 FPS"), (1000 / 30d, "30 FPS")];

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        if (Values is not { Length: > 1 } values || w < 10 || h < 10) return;

        var max = Math.Max(values.Max() * 1.1, 8);
        double Y(double ms) => h - Math.Min(ms, max) / max * h;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        foreach (var (ms, label) in Marks.Where(m => m.Ms < max))
        {
            var y = Y(ms);
            dc.DrawLine(GridPen, new Point(0, y), new Point(w, y));
            var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 10, LabelBrush, dpi);
            dc.DrawText(text, new Point(w - text.Width - 2, y - text.Height - 1));
        }

        var line = new StreamGeometry();
        var area = new StreamGeometry();
        var step = w / (values.Length - 1);
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(0, Y(values[0])), false, false);
            for (var i = 1; i < values.Length; i++) ctx.LineTo(new Point(i * step, Y(values[i])), true, false);
        }
        using (var ctx = area.Open())
        {
            ctx.BeginFigure(new Point(0, h), true, true);
            for (var i = 0; i < values.Length; i++) ctx.LineTo(new Point(i * step, Y(values[i])), false, false);
            ctx.LineTo(new Point(w, h), false, false);
        }
        line.Freeze();
        area.Freeze();
        dc.DrawGeometry(FillBrush, null, area);
        dc.DrawGeometry(null, new Pen(LineBrush, 1.4), line);
    }
}
