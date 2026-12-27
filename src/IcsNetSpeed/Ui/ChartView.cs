using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using IcsNetSpeed.Core;

namespace IcsNetSpeed.Ui;

public sealed class ChartView : FrameworkElement
{
    public static readonly DependencyProperty ReadingsProperty = DependencyProperty.Register(
        nameof(Readings), typeof(IList<Reading>), typeof(ChartView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IList<Reading>? Readings
    {
        get => (IList<Reading>?)GetValue(ReadingsProperty);
        set => SetValue(ReadingsProperty, value);
    }

    public ChartView()
    {
        SnapsToDevicePixels = true;
        FlowDirection = System.Windows.FlowDirection.LeftToRight;
        ThemeManager.Changed += InvalidateVisual;
        Loaded += (_, __) => InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 40 || h < 40) return;

        var text = ThemeManager.Brush("TextBrush");
        var muted = ThemeManager.Brush("MutedBrush");
        var grid = ThemeManager.Brush("GridBrush");
        var down = ThemeManager.Brush("ChartDownloadBrush");
        var ping = ThemeManager.Brush("ChartPingBrush");

        var data = (Readings ?? new List<Reading>()).Where(r => !r.Failed).ToList();
        var rtl = Strings.IsArabic;
        double leftPad = rtl ? 40 : 46, rightPad = rtl ? 46 : 40, topPad = 26, bottomPad = 24;
        var plot = new Rect(leftPad, topPad, Math.Max(10, w - leftPad - rightPad), Math.Max(10, h - topPad - bottomPad));

        var pen = new Pen(grid, 1);
        pen.Freeze();

        double maxDown = 10, maxPing = 20;
        if (data.Count > 0)
        {
            maxDown = Math.Max(10, data.Max(r => r.DownloadMbps) * 1.15);
            maxPing = Math.Max(20, data.Max(r => r.PingMs) * 1.25);
        }

        for (var i = 0; i <= 4; i++)
        {
            var y = plot.Bottom - plot.Height * i / 4.0;
            dc.DrawLine(pen, new Point(plot.Left, y), new Point(plot.Right, y));
            var label = (maxDown * i / 4.0).ToString("0", CultureInfo.InvariantCulture);
            var ft = Text(label, 10, muted);
            dc.DrawText(ft, new Point(plot.Left - ft.Width - 6, y - ft.Height / 2));
            var ft2 = Text((maxPing * i / 4.0).ToString("0", CultureInfo.InvariantCulture), 10, muted);
            dc.DrawText(ft2, new Point(plot.Right + 6, y - ft2.Height / 2));
        }

        // legend
        var legendDown = Text(Strings.Get("DownloadShort"), 10.5, muted);
        var legendPing = Text(Strings.Get("PingShort"), 10.5, muted);
        var lx = rtl ? plot.Left : plot.Right - (legendDown.Width + legendPing.Width + 42);
        var ly = 6.0;
        var dot = new SolidColorBrush(((SolidColorBrush)down).Color);
        dc.DrawEllipse(down, null, new Point(lx + 4, ly + 7), 4, 4);
        dc.DrawText(legendDown, new Point(lx + 12, ly));
        var px = lx + 12 + legendDown.Width + 16;
        dc.DrawEllipse(ping, null, new Point(px + 4, ly + 7), 4, 4);
        dc.DrawText(legendPing, new Point(px + 12, ly));

        if (data.Count < 2)
        {
            var empty = Text(Strings.Get("NoData"), 12, muted);
            dc.DrawText(empty, new Point(plot.Left + (plot.Width - empty.Width) / 2, plot.Top + plot.Height / 2 - 8));
            return;
        }

        var n = data.Count;
        Func<int, double> xAt = i => plot.Left + (n == 1 ? plot.Width / 2 : plot.Width * i / (n - 1.0));
        Func<double, double> yDown = v => plot.Bottom - plot.Height * (v / maxDown);
        Func<double, double> yPing = v => plot.Bottom - plot.Height * (v / maxPing);

        // download area
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(xAt(0), plot.Bottom), true, true);
            for (var i = 0; i < n; i++) ctx.LineTo(new Point(xAt(i), yDown(data[i].DownloadMbps)), true, false);
            ctx.LineTo(new Point(xAt(n - 1), plot.Bottom), true, false);
        }
        geo.Freeze();
        var fill = new SolidColorBrush(((SolidColorBrush)down).Color) { Opacity = 0.13 };
        fill.Freeze();
        dc.DrawGeometry(fill, null, geo);

        var downPen = new Pen(down, 2.0) { LineJoin = PenLineJoin.Round };
        downPen.Freeze();
        var downGeo = new StreamGeometry();
        using (var ctx = downGeo.Open())
        {
            ctx.BeginFigure(new Point(xAt(0), yDown(data[0].DownloadMbps)), false, false);
            for (var i = 1; i < n; i++) ctx.LineTo(new Point(xAt(i), yDown(data[i].DownloadMbps)), true, false);
        }
        downGeo.Freeze();
        dc.DrawGeometry(null, downPen, downGeo);

        var pingPen = new Pen(ping, 1.6) { DashStyle = new DashStyle(new double[] { 3, 2.5 }, 0) };
        pingPen.Freeze();
        var pingGeo = new StreamGeometry();
        using (var ctx = pingGeo.Open())
        {
            ctx.BeginFigure(new Point(xAt(0), yPing(data[0].PingMs)), false, false);
            for (var i = 1; i < n; i++) ctx.LineTo(new Point(xAt(i), yPing(data[i].PingMs)), true, false);
        }
        pingGeo.Freeze();
        dc.DrawGeometry(null, pingPen, pingGeo);

        // last point marker
        dc.DrawEllipse(down, null, new Point(xAt(n - 1), yDown(data[n - 1].DownloadMbps)), 3.4, 3.4);

        // x labels
        var firstLabel = Text(data[0].Timestamp.ToString("HH:mm", CultureInfo.InvariantCulture), 10, muted);
        var lastLabel = Text(data[n - 1].Timestamp.ToString("HH:mm", CultureInfo.InvariantCulture), 10, muted);
        dc.DrawText(firstLabel, new Point(plot.Left, plot.Bottom + 5));
        dc.DrawText(lastLabel, new Point(plot.Right - lastLabel.Width, plot.Bottom + 5));
        if (n > 4)
        {
            var midLabel = Text(data[n / 2].Timestamp.ToString("HH:mm", CultureInfo.InvariantCulture), 10, muted);
            dc.DrawText(midLabel, new Point(plot.Left + (plot.Width - midLabel.Width) / 2, plot.Bottom + 5));
        }
    }

    private FormattedText Text(string s, double size, Brush brush)
    {
        return new FormattedText(s, CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
}
