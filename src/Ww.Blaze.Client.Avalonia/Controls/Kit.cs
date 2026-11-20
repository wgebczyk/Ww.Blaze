using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Shared helpers for the kit controls.</summary>
internal static class Kit
{
    public static IBrush Brush(this Control c, string name) =>
        c.TryFindResource($"Bz{name}Brush", c.ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Magenta;

    public static Color ColorOf(this Control c, string name) =>
        c.TryFindResource($"Bz{name}Color", c.ActualThemeVariant, out var v) && v is Color col ? col : Colors.Magenta;

    /// <summary>Octagon: the rectangle inset by <paramref name="inset"/> with every corner cut by <paramref name="cut"/> px.</summary>
    public static StreamGeometry CutCorners(Rect box, double inset, double cut)
    {
        var x = box.X + inset; var y = box.Y + inset;
        var w = box.Width - 2 * inset; var h = box.Height - 2 * inset;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(x + cut, y), true);
            c.LineTo(new Point(x + w - cut, y));
            c.LineTo(new Point(x + w, y + cut));
            c.LineTo(new Point(x + w, y + h - cut));
            c.LineTo(new Point(x + w - cut, y + h));
            c.LineTo(new Point(x + cut, y + h));
            c.LineTo(new Point(x, y + h - cut));
            c.LineTo(new Point(x, y + cut));
            c.EndFigure(true);
        }
        return g;
    }
}

public enum ButtonKind { Primary, Secondary, Danger, Ghost }
public enum ButtonSize { Normal, Small }

/// <summary>Cut-corner button (DSKit). One primary per screen. Disabled draws the Locked look.</summary>
public class BzButton : Button
{
    public static readonly StyledProperty<ButtonKind> KindProperty = AvaloniaProperty.Register<BzButton, ButtonKind>(nameof(Kind), ButtonKind.Secondary);
    public static readonly StyledProperty<ButtonSize> SizeProperty = AvaloniaProperty.Register<BzButton, ButtonSize>(nameof(Size));

    static BzButton()
    {
        AffectsRender<BzButton>(KindProperty, SizeProperty, IsEnabledProperty, IsPointerOverProperty, IsPressedProperty);
        KindProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        SizeProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        IsEnabledProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
    }

    public BzButton() => UpdateLook();

    public ButtonKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public ButtonSize Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateLook();
    }

    private (string Line, string Text) Colours() => !IsEnabled ? ("Line", "Disabled") : Kind switch
    {
        ButtonKind.Primary => ("Primary", "Ground"),
        ButtonKind.Danger => ("Red", "DangerText"),
        ButtonKind.Ghost => ("GoldLine", "StatusText"),
        _ => ("Gold", "Parchment"),
    };

    private void UpdateLook()
    {
        Height = Size == ButtonSize.Small ? 34 : 42;
        FontSize = Size == ButtonSize.Small ? 15 : 17;
        Foreground = this.Brush(Colours().Text);
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        var box = new Rect(Bounds.Size);
        var (line, _) = Colours();
        IBrush outline = line == "Primary" ? new SolidColorBrush(Color.Parse("#f0a35e")) : this.Brush(line);
        IBrush fill = !IsEnabled ? this.Brush("Panel") : Kind switch
        {
            ButtonKind.Primary => this.Brush("PrimaryButton"),
            ButtonKind.Danger => this.Brush("BtnDanger"),
            ButtonKind.Ghost => this.Brush("Ground"),
            _ => this.Brush("BtnSecondary"),
        };
        ctx.DrawGeometry(outline, null, Kit.CutCorners(box, 0, 9));
        ctx.DrawGeometry(fill, null, Kit.CutCorners(box, 1, 8));
        if (IsEnabled && IsPointerOver)
            ctx.DrawGeometry(new SolidColorBrush(Colors.White, IsPressed ? 0.0 : 0.08), null, Kit.CutCorners(box, 1, 8));
    }
}

/// <summary>Health-style bar: 1 px gold box, fill with a light top edge, ticks at 25 %, 50 % and 75 %.</summary>
public class BzBar : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<BzBar, double>(nameof(Fraction), 1, coerce: (_, v) => Math.Clamp(v, 0, 1));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<BzBar, IBrush?>(nameof(Fill));

    static BzBar() => AffectsRender<BzBar>(FractionProperty, FillProperty);

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    /// <summary>Null picks the health colour from the fraction: green above half, gold above a quarter, red below.</summary>
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    public static string HealthColour(double fraction) => fraction > 0.5 ? "Green" : fraction > 0.25 ? "Gold" : "Red";

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 200 : available.Width, Math.Min(12, available.Height));

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width; var h = Bounds.Height;
        ctx.DrawRectangle(this.Brush("FrameGap"), new Pen(this.Brush("Gold"), 1), new Rect(0.5, 0.5, w - 1, h - 1));
        var fw = (w - 4) * Fraction;
        if (fw > 0)
        {
            var r = new Rect(2, 2, fw, h - 4);
            ctx.DrawRectangle(Fill ?? this.Brush(HealthColour(Fraction)), null, r);
            ctx.DrawRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(77, 255, 255, 255), 0), new GradientStop(Color.FromArgb(38, 0, 0, 0), 1) },
            }, null, r);
        }
        var tick = this.Brush("GoldLine");
        foreach (var p in new[] { 0.25, 0.5, 0.75 })
            ctx.DrawRectangle(tick, null, new Rect(Math.Round(1 + (w - 2) * p), -2, 1, h + 2));
    }
}

public enum PipShape { Diamond, Drop }

/// <summary>A row of pips: filled ones in <see cref="FilledBrush"/>, free ones as an outline. Diamonds are surge and rune
/// sockets (colour per category); drops are Wounds.</summary>
public class BzPips : Control
{
    public static readonly StyledProperty<int> TotalProperty = AvaloniaProperty.Register<BzPips, int>(nameof(Total), 3);
    public static readonly StyledProperty<int> FilledProperty = AvaloniaProperty.Register<BzPips, int>(nameof(Filled));
    public static readonly StyledProperty<PipShape> ShapeProperty = AvaloniaProperty.Register<BzPips, PipShape>(nameof(Shape));
    public static readonly StyledProperty<IBrush?> FilledBrushProperty = AvaloniaProperty.Register<BzPips, IBrush?>(nameof(FilledBrush));

    private static readonly Geometry Diamond = Geometry.Parse("M6 .5 L11.5 6 L6 11.5 L.5 6 Z");
    private static readonly Geometry Drop = Geometry.Parse("M8 1 C11 6 13 9 13 12 A5 5 0 0 1 3 12 C3 9 5 6 8 1 Z");

    static BzPips()
    {
        AffectsRender<BzPips>(TotalProperty, FilledProperty, ShapeProperty, FilledBrushProperty);
        AffectsMeasure<BzPips>(TotalProperty, ShapeProperty);
    }

    public int Total { get => GetValue(TotalProperty); set => SetValue(TotalProperty, value); }
    public int Filled { get => GetValue(FilledProperty); set => SetValue(FilledProperty, value); }
    public PipShape Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public IBrush? FilledBrush { get => GetValue(FilledBrushProperty); set => SetValue(FilledBrushProperty, value); }

    private (double W, double H, double Gap) Cell => Shape == PipShape.Diamond ? (11, 11, 4) : (12, 14, 5);

    protected override Size MeasureOverride(Size available)
    {
        var (w, h, gap) = Cell;
        return new Size(Math.Max(0, Total) * w + Math.Max(0, Total - 1) * gap, h);
    }

    public override void Render(DrawingContext ctx)
    {
        var (w, h, gap) = Cell;
        var diamond = Shape == PipShape.Diamond;
        var on = FilledBrush ?? this.Brush(diamond ? "Gold" : "Red");
        var off = this.Brush("Faint");
        var geo = diamond ? Diamond : Drop;
        var scale = diamond ? 11.0 / 12 : 12.0 / 16;
        var sw = diamond ? 1.3 : 1.6;
        for (var i = 0; i < Total; i++)
        {
            var filled = i < Filled;
            using (ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(i * (w + gap), 0)))
                ctx.DrawGeometry(filled ? on : null, new Pen(filled ? on : off, sw, lineJoin: PenLineJoin.Round), geo);
        }
    }
}

/// <summary>Round medallion with a dashed inner ring and a one-stroke icon on a 24 px grid.</summary>
public class BzMedallion : Control
{
    public static readonly StyledProperty<double> DiameterProperty = AvaloniaProperty.Register<BzMedallion, double>(nameof(Diameter), 48);
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<BzMedallion, Geometry?>(nameof(Icon));
    public static readonly StyledProperty<IBrush?> IconBrushProperty = AvaloniaProperty.Register<BzMedallion, IBrush?>(nameof(IconBrush));

    static BzMedallion()
    {
        AffectsRender<BzMedallion>(DiameterProperty, IconProperty, IconBrushProperty);
        AffectsMeasure<BzMedallion>(DiameterProperty);
    }

    public double Diameter { get => GetValue(DiameterProperty); set => SetValue(DiameterProperty, value); }
    public Geometry? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public IBrush? IconBrush { get => GetValue(IconBrushProperty); set => SetValue(IconBrushProperty, value); }

    protected override Size MeasureOverride(Size available) => new(Diameter, Diameter);

    /// <summary>Icon size on the boards: 16 at 36, 26 at 48, 34 at 64.</summary>
    public static double IconSize(double d) => d <= 36 ? d * 16 / 36 : d <= 48 ? d * 26 / 48 : d * 34 / 64;

    public override void Render(DrawingContext ctx)
    {
        var d = Diameter;
        var s = d / 52;
        var gold = this.Brush("Gold");
        using (ctx.PushTransform(Matrix.CreateScale(s, s)))
        {
            ctx.DrawEllipse(this.Brush("FrameGap"), new Pen(gold, 1.5), new Point(26, 26), 24.5, 24.5);
            ctx.DrawEllipse(null, new Pen(this.Brush("GoldLine"), 1, new DashStyle([1.5, 3.2], 0)), new Point(26, 26), 20, 20);
        }
        if (Icon is { } icon)
        {
            var px = IconSize(d);
            var k = px / 24;
            using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation((d - px) / 2, (d - px) / 2)))
                ctx.DrawGeometry(null, new Pen(IconBrush ?? gold, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), icon);
        }
    }
}

/// <summary>Cut-corner portrait, 58 px: gold edge, dark line, picture. Without art it draws a placeholder bust on the class colour.</summary>
public class BzPortrait : Control
{
    public static readonly StyledProperty<IBrush?> ClassBrushProperty = AvaloniaProperty.Register<BzPortrait, IBrush?>(nameof(ClassBrush));

    private static readonly Geometry Bust = Geometry.Parse("M7 54 C7 41 16 35.5 27 35.5 C38 35.5 47 41 47 54 Z");

    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<BzPortrait, double>(nameof(Size), 58);

    static BzPortrait()
    {
        AffectsRender<BzPortrait>(ClassBrushProperty, SizeProperty);
        AffectsMeasure<BzPortrait>(SizeProperty);
    }

    /// <summary>Edge length in px: 58 in the kit, 46 in the party rail. Everything scales with it.</summary>
    public double Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    public IBrush? ClassBrush { get => GetValue(ClassBrushProperty); set => SetValue(ClassBrushProperty, value); }

    protected override Size MeasureOverride(Size available) => new(Size, Size);

    public override void Render(DrawingContext ctx)
    {
        var k0 = Size / 58;
        using var scale = ctx.PushTransform(Matrix.CreateScale(k0, k0));
        var box = new Rect(0, 0, 58, 58);
        ctx.DrawGeometry(this.Brush("Gold"), null, Kit.CutCorners(box, 0, 8));
        ctx.DrawGeometry(this.Brush("FrameGap"), null, Kit.CutCorners(box, 2, 6));
        var pic = Kit.CutCorners(box, 3, 5);
        ctx.DrawGeometry(ClassBrush ?? this.Brush("Cyan"), null, pic);
        ctx.DrawGeometry(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromArgb(77, 255, 255, 255), 0), new GradientStop(Color.FromArgb(89, 0, 0, 0), 1) },
        }, null, pic);
        var dark = new SolidColorBrush(this.ColorOf("Ground"), 0.6);
        var k = 52.0 / 54;
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(3, 3)))
        {
            ctx.DrawEllipse(dark, null, new Point(27, 21), 9.5, 9.5);
            ctx.DrawGeometry(dark, null, Bust);
        }
    }
}

public enum DividerStyle { Plain, Ornate }

/// <summary>Divider: a plain hairline, or a gold line with a centre diamond and two side diamonds.</summary>
public class BzDivider : Control
{
    public static readonly StyledProperty<DividerStyle> StyleKindProperty = AvaloniaProperty.Register<BzDivider, DividerStyle>(nameof(StyleKind));

    private static readonly Geometry Diamonds = Geometry.Parse("M120 1 L127 8 L120 15 L113 8 Z M105 5 L108 8 L105 11 L102 8 Z M135 5 L138 8 L135 11 L132 8 Z");

    static BzDivider()
    {
        AffectsRender<BzDivider>(StyleKindProperty);
        AffectsMeasure<BzDivider>(StyleKindProperty);
    }

    public DividerStyle StyleKind { get => GetValue(StyleKindProperty); set => SetValue(StyleKindProperty, value); }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 240 : available.Width, StyleKind == DividerStyle.Plain ? 1 : 16);

    public override void Render(DrawingContext ctx)
    {
        if (StyleKind == DividerStyle.Plain)
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#4a3d22")), null, new Rect(0, 0, Bounds.Width, 1));
            return;
        }
        var gold = this.Brush("Gold");
        var cx = Bounds.Width / 2 - 120;
        using (ctx.PushTransform(Matrix.CreateTranslation(cx, 0)))
        {
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(this.ColorOf("Gold"), 0.7), 1), Geometry.Parse("M4 8 H96 M144 8 H236"));
            ctx.DrawGeometry(gold, null, Diamonds);
        }
    }
}

/// <summary>Stepper: a minus button, the value, a plus button. Raises <see cref="ValueChanged"/> within the limits.</summary>
public class BzStepper : UserControl
{
    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<BzStepper, int>(nameof(Value));
    public static readonly StyledProperty<int> MinimumProperty = AvaloniaProperty.Register<BzStepper, int>(nameof(Minimum));
    public static readonly StyledProperty<int> MaximumProperty = AvaloniaProperty.Register<BzStepper, int>(nameof(Maximum), 99);

    private readonly TextBlock _value = new() { MinWidth = 28, TextAlignment = TextAlignment.Center, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
    private readonly BzFrame _minus = Cell("−");
    private readonly BzFrame _plus = Cell("+");

    static BzStepper()
    {
        ValueProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        MinimumProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        MaximumProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
    }

    public BzStepper()
    {
        _minus.PointerPressed += (_, _) => Step(-1);
        _plus.PointerPressed += (_, _) => Step(1);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _minus, _value, _plus } };
        Refresh();
    }

    public int Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public int Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public event EventHandler? ValueChanged;

    public bool CanDecrease => Value > Minimum;
    public bool CanIncrease => Value < Maximum;

    private static BzFrame Cell(string text) => new()
    {
        Level = 1,
        Width = 26,
        Height = 26,
        Cursor = new Cursor(StandardCursorType.Hand),
        Content = new TextBlock { Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.Bold },
    };

    public void Step(int delta)
    {
        var next = Math.Clamp(Value + delta, Minimum, Maximum);
        if (next == Value) return;
        Value = next;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh()
    {
        _value.Text = Value.ToString();
        _minus.State = CanDecrease ? FrameState.Normal : FrameState.Locked;
        _plus.State = CanIncrease ? FrameState.Normal : FrameState.Locked;
    }
}
