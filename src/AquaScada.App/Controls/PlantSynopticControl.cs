using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AquaScada.App.Controls;

/// <summary>
/// Sinóptico animado de la red de bombeo de la UCI: fuentes Rincón 5 y Ariguanabo,
/// tanque apoyado (con forma de hongo y nivel ondulante), estación de bombeo al campus,
/// reparto por zonas, programa horario y flujo animado por las tuberías.
/// Todo se dibuja con DrawingContext en un espacio lógico de 340×326.
/// </summary>
public sealed class PlantSynopticControl : Control
{
    private const double DesignW = 340;
    private const double DesignH = 326;
    private const double InnerX = 135, InnerW = 90, InnerTop = 36, InnerBottom = 191, InnerH = 155;

    // ───────── Propiedades enlazables ─────────
    public static readonly StyledProperty<double> NivelProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(Nivel));

    public static readonly StyledProperty<double> VolumenProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(Volumen));

    public static readonly StyledProperty<bool> HasDataProperty =
        AvaloniaProperty.Register<PlantSynopticControl, bool>(nameof(HasData));

    public static readonly StyledProperty<bool> IsConnectedProperty =
        AvaloniaProperty.Register<PlantSynopticControl, bool>(nameof(IsConnected));

    public static readonly StyledProperty<bool> Rincon5OnProperty =
        AvaloniaProperty.Register<PlantSynopticControl, bool>(nameof(Rincon5On));

    public static readonly StyledProperty<bool> AriguanaboOnProperty =
        AvaloniaProperty.Register<PlantSynopticControl, bool>(nameof(AriguanaboOn));

    public static readonly StyledProperty<bool> BombeoOnProperty =
        AvaloniaProperty.Register<PlantSynopticControl, bool>(nameof(BombeoOn));

    public static readonly StyledProperty<double> CaudalRincon5Property =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalRincon5));

    public static readonly StyledProperty<double> CaudalAriguanaboProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalAriguanabo));

    public static readonly StyledProperty<double> CaudalBombeoProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalBombeo));

    public static readonly StyledProperty<double> PresionProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(Presion));

    public static readonly StyledProperty<double> CaudalResidenciasProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalResidencias));

    public static readonly StyledProperty<double> CaudalDocenciaProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalDocencia));

    public static readonly StyledProperty<double> CaudalComedoresProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalComedores));

    public static readonly StyledProperty<double> CaudalHospitalProperty =
        AvaloniaProperty.Register<PlantSynopticControl, double>(nameof(CaudalHospital));

    public double Nivel { get => GetValue(NivelProperty); set => SetValue(NivelProperty, value); }
    public double Volumen { get => GetValue(VolumenProperty); set => SetValue(VolumenProperty, value); }
    public bool HasData { get => GetValue(HasDataProperty); set => SetValue(HasDataProperty, value); }
    public bool IsConnected { get => GetValue(IsConnectedProperty); set => SetValue(IsConnectedProperty, value); }
    public bool Rincon5On { get => GetValue(Rincon5OnProperty); set => SetValue(Rincon5OnProperty, value); }
    public bool AriguanaboOn { get => GetValue(AriguanaboOnProperty); set => SetValue(AriguanaboOnProperty, value); }
    public bool BombeoOn { get => GetValue(BombeoOnProperty); set => SetValue(BombeoOnProperty, value); }
    public double CaudalRincon5 { get => GetValue(CaudalRincon5Property); set => SetValue(CaudalRincon5Property, value); }
    public double CaudalAriguanabo { get => GetValue(CaudalAriguanaboProperty); set => SetValue(CaudalAriguanaboProperty, value); }
    public double CaudalBombeo { get => GetValue(CaudalBombeoProperty); set => SetValue(CaudalBombeoProperty, value); }
    public double Presion { get => GetValue(PresionProperty); set => SetValue(PresionProperty, value); }
    public double CaudalResidencias { get => GetValue(CaudalResidenciasProperty); set => SetValue(CaudalResidenciasProperty, value); }
    public double CaudalDocencia { get => GetValue(CaudalDocenciaProperty); set => SetValue(CaudalDocenciaProperty, value); }
    public double CaudalComedores { get => GetValue(CaudalComedoresProperty); set => SetValue(CaudalComedoresProperty, value); }
    public double CaudalHospital { get => GetValue(CaudalHospitalProperty); set => SetValue(CaudalHospitalProperty, value); }

    static PlantSynopticControl()
    {
        AffectsRender<PlantSynopticControl>(
            NivelProperty, VolumenProperty, HasDataProperty, IsConnectedProperty,
            Rincon5OnProperty, AriguanaboOnProperty, BombeoOnProperty,
            CaudalRincon5Property, CaudalAriguanaboProperty, CaudalBombeoProperty, PresionProperty,
            CaudalResidenciasProperty, CaudalDocenciaProperty, CaudalComedoresProperty, CaudalHospitalProperty);
    }

    // ───────── Paleta y plumas ─────────
    private static readonly Typeface Regular = new(FontFamily.Default, FontStyle.Normal, FontWeight.Normal);
    private static readonly Typeface SemiBold = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface Bold = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

    private static readonly IBrush TextMain = new SolidColorBrush(Color.Parse("#F1F5F9"));
    private static readonly IBrush TextLabel = new SolidColorBrush(Color.Parse("#CBD5E1"));
    private static readonly IBrush TextMuted = new SolidColorBrush(Color.Parse("#8FA3BF"));
    private static readonly IBrush TextMutedBlue = new SolidColorBrush(Color.Parse("#7C90AD"));
    private static readonly IBrush TextCyan = new SolidColorBrush(Color.Parse("#7DD3FC"));
    private static readonly IBrush TextOk = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush TextWarn = new SolidColorBrush(Color.Parse("#FBBF24"));
    private static readonly IBrush TextDanger = new SolidColorBrush(Color.Parse("#F87171"));
    private static readonly IBrush TextOff = new SolidColorBrush(Color.Parse("#6B7F99"));
    private static readonly IBrush TextDark = new SolidColorBrush(Color.Parse("#04211A"));
    private static readonly IBrush TextShadow = new SolidColorBrush(Color.FromArgb(190, 7, 14, 26));

    private static readonly IBrush TankBg = new SolidColorBrush(Color.Parse("#0D1A2C"));
    private static readonly IBrush BoxBg = new SolidColorBrush(Color.Parse("#10233B"));
    private static readonly IBrush OnFill = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush OffFill = new SolidColorBrush(Color.Parse("#1B2B42"));
    private static readonly IBrush FlowDot = new SolidColorBrush(Color.Parse("#E0F7FF"));
    private static readonly IBrush FlowDotHalo = new SolidColorBrush(Color.FromArgb(80, 34, 211, 238));

    private static readonly IBrush WaterBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = new GradientStops
        {
            new GradientStop(Color.FromArgb(238, 56, 189, 248), 0),
            new GradientStop(Color.FromArgb(246, 3, 105, 161), 1),
        },
    };

    private static readonly Pen PipeOuterPen = MakePen(new SolidColorBrush(Color.Parse("#1B2E48")), 7.5);
    private static readonly Pen PipeInnerPen = MakePen(new SolidColorBrush(Color.Parse("#2D4E75")), 4.2);
    private static readonly Pen TankStrokePen = MakePen(new SolidColorBrush(Color.Parse("#5EA8DC")), 2.2);
    private static readonly Pen TankRimPen = MakePen(new SolidColorBrush(Color.Parse("#2A4466")), 1.4);
    private static readonly Pen TankTickPen = MakePen(new SolidColorBrush(Color.FromArgb(130, 224, 242, 255)), 1.2);
    private static readonly Pen WaterSurfacePen = MakePen(new SolidColorBrush(Color.Parse("#BAE6FD")), 1.5);
    private static readonly Pen BoxPen = MakePen(new SolidColorBrush(Color.Parse("#2C4A6E")), 1.3);
    private static readonly Pen OnStrokePen = MakePen(new SolidColorBrush(Color.Parse("#6EE7B7")), 2.0);
    private static readonly Pen OffStrokePen = MakePen(new SolidColorBrush(Color.Parse("#3B5272")), 2.0);

    private static readonly Point[] RinconPath = { new(100, 68), new(118, 68), new(118, 94), new(128, 94) };
    private static readonly Point[] AriguanaboPath = { new(100, 196), new(118, 196), new(118, 108), new(128, 108) };
    private static readonly Point[] OutfallPath = { new(180, 198), new(180, 266) };
    private static readonly Point[] CampusPath = { new(180, 250), new(252, 250) };

    private readonly DispatcherTimer _timer;
    private double _animTime;

    public PlantSynopticControl()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) =>
        {
            _animTime += 0.04;
            InvalidateVisual();
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w < 20 || h < 20)
        {
            return;
        }

        var scale = Math.Min(w / DesignW, h / DesignH);
        var ox = (w - DesignW * scale) / 2;
        var oy = (h - DesignH * scale) / 2;

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(ox, oy)))
        {
            DrawScene(context);
        }

        if (!IsConnected || !HasData)
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, 8, 14, 26)), null, new Rect(0, 0, w, h), 10, 10);

            var text = !IsConnected ? "SIN CONEXIÓN AL BROKER" : "ESPERANDO TELEMETRÍA…";
            var accent = Color.Parse(!IsConnected ? "#FBBF24" : "#67E8F9");
            var accentBrush = new SolidColorBrush(accent);
            var ft = MakeText(text, 11, accentBrush, Bold);
            var pillW = ft.Width + 36;
            const double pillH = 30;
            var pill = new Rect((w - pillW) / 2, (h - pillH) / 2, pillW, pillH);
            context.DrawRectangle(
                new SolidColorBrush(Color.FromArgb(238, 15, 23, 39)),
                new Pen(accentBrush, 1.3),
                pill,
                15,
                15);
            context.DrawText(ft, new Point((w - ft.Width) / 2, (h - ft.Height) / 2));
        }
    }

    private void DrawScene(DrawingContext ctx)
    {
        // 1) Tuberías
        DrawPipe(ctx, RinconPath);
        DrawPipe(ctx, AriguanaboPath);
        DrawPipe(ctx, OutfallPath);
        DrawPipe(ctx, CampusPath);

        // 2) Puntos de flujo animados
        if (HasData && Rincon5On && CaudalRincon5 > 0.5)
        {
            DrawFlowDots(ctx, RinconPath, 92);
        }

        if (HasData && AriguanaboOn && CaudalAriguanabo > 0.5)
        {
            DrawFlowDots(ctx, AriguanaboPath, 84);
        }

        if (HasData && BombeoOn && CaudalBombeo > 0.5)
        {
            DrawFlowDots(ctx, OutfallPath, 96);
            DrawFlowDots(ctx, CampusPath, 96);
        }

        // 3) Fuentes de abasto
        DrawSourceCard(ctx, 22, "RINCÓN 5", "pozo principal", "P5", Rincon5On, CaudalRincon5);
        DrawSourceCard(ctx, 150, "ARIGUANABO", "fuente alternativa", "PA", AriguanaboOn, CaudalAriguanabo);

        // 4) Tanque apoyado (forma de hongo)
        DrawTank(ctx);

        // 5) Estación de bombeo al campus
        DrawPump(ctx, 180, 250, HasData && BombeoOn, "P2", 15);

        // 6) Caja del campus con caudales por zona
        DrawCampus(ctx);

        // 7) Programa horario y referencia de consumo
        DrawSchedule(ctx);

        // 8) Etiquetas de la estación de bombeo
        TextCentered(ctx, "Estación de bombeo", 180, 268, 7.8, TextLabel, SemiBold);
        if (HasData)
        {
            var estado = BombeoOn ? "EN MARCHA" : "DETENIDA";
            var linea = $"{estado} · {CaudalBombeo.ToString("F1", CultureInfo.InvariantCulture)} m³/h";
            TextCentered(ctx, linea, 180, 279.5, 7.8, BombeoOn ? TextOk : TextOff, Bold);
            var presionBaja = BombeoOn && Presion < 2.0;
            var presionTxt = $"Presión {Presion.ToString("F2", CultureInfo.InvariantCulture)} bar";
            TextCentered(ctx, presionTxt, 180, 291.5, 7.4, presionBaja ? TextWarn : TextMuted, Regular);
            if (presionBaja)
            {
                TextCentered(ctx, "pisos superiores en riesgo", 180, 302.5, 6.6, TextWarn, SemiBold);
            }
        }
        else
        {
            TextCentered(ctx, "sin datos", 180, 279.5, 7.8, TextOff, SemiBold);
        }
    }

    private void DrawSourceCard(DrawingContext ctx, double y, string title, string subtitle, string pumpLabel, bool on, double caudal)
    {
        var rect = new Rect(2, y, 98, 74);
        ctx.DrawRectangle(BoxBg, BoxPen, rect, 8, 8);

        TextAt(ctx, title, 8, y + 4, 8.8, TextCyan, Bold);
        TextAt(ctx, subtitle, 8, y + 15.5, 6.4, TextMutedBlue, Regular);

        var active = HasData && on;
        DrawPump(ctx, 21, y + 46, active, pumpLabel, 12);

        if (HasData)
        {
            TextAt(ctx, active ? "EN MARCHA" : "DETENIDA", 38, y + 35, 7.4, active ? TextOk : TextOff, Bold);
            var flow = $"{caudal.ToString("F1", CultureInfo.InvariantCulture)} m³/h";
            TextAt(ctx, flow, 38, y + 47, 7.1, active ? TextLabel : TextMuted, Regular);
        }
        else
        {
            TextAt(ctx, "sin datos", 38, y + 35, 7.4, TextOff, SemiBold);
            TextAt(ctx, "-- m³/h", 38, y + 47, 7.1, TextOff, Regular);
        }
    }

    private void DrawTank(DrawingContext ctx)
    {
        TextCentered(ctx, "TANQUE APOYADO · 3 000 m³", 180, 1, 7.8, TextCyan, SemiBold);

        // Cuerpo
        var tankRect = new Rect(128, 27, 104, 171);
        ctx.DrawRectangle(TankBg, null, tankRect, 9, 9);

        if (HasData)
        {
            var frac = Math.Clamp(Nivel / 100.0, 0, 1);
            if (frac > 0.004)
            {
                DrawWater(ctx, frac);
            }

            for (var i = 1; i <= 3; i++)
            {
                var y = InnerBottom - InnerH * (i * 0.25);
                ctx.DrawLine(TankTickPen, new Point(InnerX + InnerW - 13, y), new Point(InnerX + InnerW - 3, y));
            }
        }

        ctx.DrawRectangle(null, TankStrokePen, tankRect, 9, 9);

        // Tapa en forma de hongo
        var capRect = new Rect(116, 16, 128, 16);
        ctx.DrawRectangle(BoxBg, TankStrokePen, capRect, 8, 8);
        ctx.DrawLine(TankRimPen, new Point(128, 22), new Point(232, 22));

        // Lectura interior
        if (HasData)
        {
            var valueText = Nivel.ToString("F1", CultureInfo.InvariantCulture);
            var ftVal = MakeText(valueText, 27, TextMain, Bold);
            var ftUnit = MakeText("%", 12.5, TextMain, SemiBold);
            var totalW = ftVal.Width + 4 + ftUnit.Width;
            var sx = 180 - totalW / 2;
            const double vy = 76;
            ctx.DrawText(MakeText(valueText, 27, TextShadow, Bold), new Point(sx, vy + 1.6));
            ctx.DrawText(MakeText("%", 12.5, TextShadow, SemiBold), new Point(sx + ftVal.Width + 4, vy + ftVal.Height - ftUnit.Height - 1.4));
            ctx.DrawText(ftVal, new Point(sx, vy));
            ctx.DrawText(ftUnit, new Point(sx + ftVal.Width + 4, vy + ftVal.Height - ftUnit.Height - 3));
        }
        else
        {
            TextCentered(ctx, "--", 180, 80, 27, TextMain, Bold);
        }

        TextCenteredShadow(ctx, "NIVEL", 180, 111, 8.0, TextLabel, SemiBold);
        if (HasData)
        {
            var vol = $"{Volumen.ToString("F0", CultureInfo.InvariantCulture)} m³";
            TextCenteredShadow(ctx, vol, 180, 124, 8.6, TextMain, SemiBold);
        }
    }

    private void DrawCampus(DrawingContext ctx)
    {
        var rect = new Rect(250, 220, 88, 92);
        ctx.DrawRectangle(BoxBg, BoxPen, rect, 8, 8);
        TextCentered(ctx, "CAMPUS UCI", 294, 225, 8.2, TextCyan, Bold);
        TextCentered(ctx, "m³/h por zona", 294, 236, 6.1, TextMutedBlue, Regular);

        var rows = new (string Name, double Value)[]
        {
            ("Residencias", CaudalResidencias),
            ("Docencia", CaudalDocencia),
            ("Comedores", CaudalComedores),
            ("Hospital", CaudalHospital),
        };

        var y = 248.0;
        foreach (var (name, value) in rows)
        {
            TextAt(ctx, name, 256, y, 7.0, TextLabel, Regular);
            var txt = HasData ? value.ToString("F1", CultureInfo.InvariantCulture) : "--";
            var brush = HasData && value > 0.5 ? TextCyan : TextOff;
            TextRight(ctx, txt, 332, y, 7.0, brush, SemiBold);
            y += 12.5;
        }
    }

    private static void DrawSchedule(DrawingContext ctx)
    {
        const double x = 4;
        TextAt(ctx, "PROGRAMA DE BOMBEO", x, 244, 7.0, TextCyan, SemiBold);
        TextAt(ctx, "06:30 – 08:30", x, 256.5, 7.0, TextLabel, Regular);
        TextAt(ctx, "17:00 – 21:00", x, 267.5, 7.0, TextLabel, Regular);
        TextAt(ctx, "22:00 – 23:00", x, 278.5, 7.0, TextLabel, Regular);
        TextAt(ctx, "Norma: 3 200 m³/día", x, 294, 6.5, TextMuted, Regular);
        TextAt(ctx, "Reserva: 3 000 m³", x, 304.5, 6.5, TextMutedBlue, Regular);
    }

    private void DrawWater(DrawingContext ctx, double frac)
    {
        var baseY = Math.Max(InnerTop + 1.5, InnerBottom - InnerH * frac);
        var surface = new List<Point>(24);
        for (double x = InnerX; x <= InnerX + InnerW + 0.01; x += 6)
        {
            var sx = Math.Min(x, InnerX + InnerW);
            var wave = Math.Sin(sx / 16.0 + _animTime * 2.2) * 1.9;
            var sy = Math.Clamp(baseY + wave, InnerTop + 1.0, InnerBottom - 0.5);
            surface.Add(new Point(sx, sy));
        }

        var water = new StreamGeometry();
        using (var g = water.Open())
        {
            g.BeginFigure(new Point(InnerX, InnerBottom), true);
            g.LineTo(surface[0]);
            for (var i = 1; i < surface.Count; i++)
            {
                g.LineTo(surface[i]);
            }

            g.LineTo(new Point(InnerX + InnerW, InnerBottom));
            g.EndFigure(true);
        }

        ctx.DrawGeometry(WaterBrush, null, water);

        var surfGeo = new StreamGeometry();
        using (var g = surfGeo.Open())
        {
            g.BeginFigure(surface[0], false);
            for (var i = 1; i < surface.Count; i++)
            {
                g.LineTo(surface[i]);
            }

            g.EndFigure(false);
        }

        ctx.DrawGeometry(null, WaterSurfacePen, surfGeo);
    }

    private void DrawPump(DrawingContext ctx, double cx, double cy, bool on, string label, double radius)
    {
        var center = new Point(cx, cy);
        if (on)
        {
            var pulse = radius + 3.1 + 2.4 * Math.Sin(_animTime * 5.0);
            var alpha = (byte)Math.Clamp(72 + 36 * Math.Sin(_animTime * 5.0 + 1.0), 0, 255);
            ctx.DrawEllipse(new SolidColorBrush(Color.FromArgb(alpha, 52, 211, 153)), null, center, pulse, pulse);
            ctx.DrawEllipse(OnFill, OnStrokePen, center, radius, radius);
            TextCenterV(ctx, label, cx, cy, radius >= 14 ? 9.5 : 8.0, TextDark, Bold);
        }
        else
        {
            ctx.DrawEllipse(OffFill, OffStrokePen, center, radius, radius);
            TextCenterV(ctx, label, cx, cy, radius >= 14 ? 9.5 : 8.0, TextMuted, Bold);
        }
    }

    private static void DrawPipe(DrawingContext ctx, IReadOnlyList<Point> pts)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(pts[0], false);
            for (var i = 1; i < pts.Count; i++)
            {
                g.LineTo(pts[i]);
            }

            g.EndFigure(false);
        }

        ctx.DrawGeometry(null, PipeOuterPen, geo);
        ctx.DrawGeometry(null, PipeInnerPen, geo);
    }

    private void DrawFlowDots(DrawingContext ctx, IReadOnlyList<Point> path, double speedPxPerSec)
    {
        var length = PathLength(path);
        if (length <= 1)
        {
            return;
        }

        const double spacing = 42;
        var count = (int)Math.Ceiling(length / spacing);
        var offset = _animTime * speedPxPerSec;
        for (var i = 0; i < count; i++)
        {
            var d = (offset + i * spacing) % length;
            var p = PointAlong(path, d);
            ctx.DrawEllipse(FlowDotHalo, null, p, 5.5, 5.5);
            ctx.DrawEllipse(FlowDot, null, p, 2.4, 2.4);
        }
    }

    private static double PathLength(IReadOnlyList<Point> pts)
    {
        var total = 0.0;
        for (var i = 0; i < pts.Count - 1; i++)
        {
            var dx = pts[i + 1].X - pts[i].X;
            var dy = pts[i + 1].Y - pts[i].Y;
            total += Math.Sqrt(dx * dx + dy * dy);
        }

        return total;
    }

    private static Point PointAlong(IReadOnlyList<Point> pts, double distance)
    {
        var remaining = distance;
        for (var i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var seg = Math.Sqrt(dx * dx + dy * dy);
            if (seg <= 0)
            {
                continue;
            }

            if (remaining <= seg)
            {
                var t = remaining / seg;
                return new Point(a.X + dx * t, a.Y + dy * t);
            }

            remaining -= seg;
        }

        return pts[pts.Count - 1];
    }

    private static Pen MakePen(IBrush brush, double thickness) =>
        new(brush, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

    private static FormattedText MakeText(string text, double size, IBrush brush, Typeface typeface) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush);

    private static void TextAt(DrawingContext ctx, string text, double x, double y, double size, IBrush brush, Typeface face) =>
        ctx.DrawText(MakeText(text, size, brush, face), new Point(x, y));

    private static void TextRight(DrawingContext ctx, string text, double rightX, double y, double size, IBrush brush, Typeface face)
    {
        var ft = MakeText(text, size, brush, face);
        ctx.DrawText(ft, new Point(rightX - ft.Width, y));
    }

    private static void TextCentered(DrawingContext ctx, string text, double centerX, double y, double size, IBrush brush, Typeface face)
    {
        var ft = MakeText(text, size, brush, face);
        ctx.DrawText(ft, new Point(centerX - ft.Width / 2, y));
    }

    private static void TextCenteredShadow(DrawingContext ctx, string text, double centerX, double y, double size, IBrush brush, Typeface face)
    {
        var ft = MakeText(text, size, TextShadow, face);
        ctx.DrawText(ft, new Point(centerX - ft.Width / 2, y + 1.3));
        var main = MakeText(text, size, brush, face);
        ctx.DrawText(main, new Point(centerX - main.Width / 2, y));
    }

    private static void TextCenterV(DrawingContext ctx, string text, double centerX, double centerY, double size, IBrush brush, Typeface face)
    {
        var ft = MakeText(text, size, brush, face);
        ctx.DrawText(ft, new Point(centerX - ft.Width / 2, centerY - ft.Height / 2));
    }
}
