using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AquaScada.App.Controls;

/// <summary>Punto de una serie para graficar.</summary>
public readonly record struct TrendPoint(DateTimeOffset Time, double Value);

/// <summary>
/// Gráfica de tendencia en tiempo real dibujada con Skia (sin dependencias externas).
/// En modo <see cref="Compact"/> actúa como sparkline sin ejes para las tarjetas KPI.
/// </summary>
public sealed class TrendChartControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<TrendPoint>?> PointsProperty =
        AvaloniaProperty.Register<TrendChartControl, IReadOnlyList<TrendPoint>?>(nameof(Points));

    public static readonly StyledProperty<string> UnitProperty =
        AvaloniaProperty.Register<TrendChartControl, string>(nameof(Unit), "");

    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<TrendChartControl, bool>(nameof(Compact));

    public static readonly StyledProperty<Color> AccentColorProperty =
        AvaloniaProperty.Register<TrendChartControl, Color>(nameof(AccentColor), Color.Parse("#22D3EE"));

    public static readonly StyledProperty<string> EmptyTextProperty =
        AvaloniaProperty.Register<TrendChartControl, string>(nameof(EmptyText), "Esperando datos del sensor…");

    private static readonly Typeface Regular = new(FontFamily.Default, FontStyle.Normal, FontWeight.Normal);
    private static readonly Typeface SemiBold = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
    private static readonly IBrush AxisTextBrush = new SolidColorBrush(Color.Parse("#7C90AD"));
    private static readonly IBrush GridBrush = new SolidColorBrush(Color.Parse("#1B2A42"));

    static TrendChartControl()
    {
        AffectsRender<TrendChartControl>(
            PointsProperty, UnitProperty, CompactProperty, AccentColorProperty, EmptyTextProperty);
    }

    public IReadOnlyList<TrendPoint>? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public string Unit
    {
        get => GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public bool Compact
    {
        get => GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    public Color AccentColor
    {
        get => GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    public string EmptyText
    {
        get => GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w < 8 || h < 8)
        {
            return;
        }

        var pts = Points;
        if (pts is null || pts.Count == 0)
        {
            if (!Compact)
            {
                var empty = Format(EmptyText, 12.5, AxisTextBrush, Regular);
                context.DrawText(empty, new Point((w - empty.Width) / 2, (h - empty.Height) / 2));
            }

            return;
        }

        var accent = AccentColor;
        var accentBrush = new SolidColorBrush(accent);

        var left = Compact ? 1.5 : 48.0;
        var right = Compact ? 1.5 : 14.0;
        var top = Compact ? 3.0 : 14.0;
        var bottom = Compact ? 3.0 : 26.0;
        var plot = new Rect(left, top, Math.Max(1, w - left - right), Math.Max(1, h - top - bottom));

        // Rango vertical con margen
        double vmin = double.MaxValue, vmax = double.MinValue;
        for (var i = 0; i < pts.Count; i++)
        {
            var v = pts[i].Value;
            if (v < vmin) vmin = v;
            if (v > vmax) vmax = v;
        }

        if (Math.Abs(vmax - vmin) < 1e-9)
        {
            var pad0 = Math.Max(0.5, Math.Abs(vmin) * 0.1);
            vmin -= pad0;
            vmax += pad0;
        }
        else
        {
            var pad = (vmax - vmin) * 0.15;
            vmin -= pad;
            vmax += pad;
        }

        var t0 = pts[0].Time;
        var t1 = pts[pts.Count - 1].Time;
        var span = (t1 - t0).TotalSeconds;

        double MapX(DateTimeOffset t) => span <= 0
            ? plot.Right - 2
            : plot.X + (t - t0).TotalSeconds / span * plot.Width;

        double MapY(double v) => plot.Bottom - (v - vmin) / (vmax - vmin) * plot.Height;

        // Rejilla y etiquetas del eje Y
        if (!Compact)
        {
            const int divisions = 4;
            var gridPen = new Pen(GridBrush, 1);
            for (var i = 0; i <= divisions; i++)
            {
                var y = plot.Y + plot.Height * i / divisions;
                var value = vmax - (vmax - vmin) * i / divisions;
                context.DrawLine(gridPen, new Point(plot.X, y), new Point(plot.Right, y));

                var label = Format(FormatAxis(value), 11, AxisTextBrush, Regular);
                context.DrawText(label, new Point(plot.X - 8 - label.Width, y - label.Height / 2));
            }

            // Ticks y etiquetas del eje X (inicio, centro, fin)
            if (span > 0.5)
            {
                var mid = t0.AddSeconds(span / 2);
                var ticks = new[]
                {
                    (Time: t0, Align: 0),
                    (Time: mid, Align: 1),
                    (Time: t1, Align: 2),
                };
                foreach (var (time, align) in ticks)
                {
                    var text = Format(time.ToLocalTime().ToString("HH:mm:ss"), 11, AxisTextBrush, Regular);
                    var x = MapX(time);
                    var lx = align == 0 ? x : align == 1 ? x - text.Width / 2 : x - text.Width;
                    context.DrawText(text, new Point(lx, plot.Bottom + 7));
                }
            }
            else
            {
                var text = Format(t1.ToLocalTime().ToString("HH:mm:ss"), 11, AxisTextBrush, Regular);
                context.DrawText(text, new Point(plot.Right - text.Width, plot.Bottom + 7));
            }
        }

        // Área rellena con degradado
        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new Point(MapX(t0), plot.Bottom), true);
            for (var i = 0; i < pts.Count; i++)
            {
                g.LineTo(new Point(MapX(pts[i].Time), MapY(pts[i].Value)));
            }

            g.LineTo(new Point(MapX(t1), plot.Bottom));
            g.EndFigure(true);
        }

        var areaBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new GradientStop(Color.FromArgb(Compact ? (byte)80 : (byte)100, accent.R, accent.G, accent.B), 0),
                new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1),
            },
        };
        context.DrawGeometry(areaBrush, null, area);

        // Línea de tendencia
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(new Point(MapX(t0), MapY(pts[0].Value)), false);
            for (var i = 1; i < pts.Count; i++)
            {
                g.LineTo(new Point(MapX(pts[i].Time), MapY(pts[i].Value)));
            }

            g.EndFigure(false);
        }

        var linePen = new Pen(accentBrush, Compact ? 1.7 : 2.3, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        context.DrawGeometry(null, linePen, line);

        // Marcador del último valor
        var last = pts[pts.Count - 1];
        var lp = new Point(MapX(last.Time), MapY(last.Value));
        if (!Compact)
        {
            context.DrawEllipse(
                new SolidColorBrush(Color.FromArgb(55, accent.R, accent.G, accent.B)), null, lp, 9, 9);
            context.DrawEllipse(accentBrush, null, lp, 3.6, 3.6);
            context.DrawEllipse(Brushes.White, null, lp, 1.3, 1.3);
        }
        else
        {
            context.DrawEllipse(accentBrush, null, lp, 2.2, 2.2);
        }
    }

    private static string FormatAxis(double v)
    {
        var a = Math.Abs(v);
        if (a >= 100) return v.ToString("F0", CultureInfo.InvariantCulture);
        if (a >= 20) return v.ToString("F1", CultureInfo.InvariantCulture);
        return v.ToString("F2", CultureInfo.InvariantCulture);
    }

    private static FormattedText Format(string text, double size, IBrush brush, Typeface typeface) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush);
}
