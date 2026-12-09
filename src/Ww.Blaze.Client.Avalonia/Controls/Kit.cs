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

/// <summary>Parchment button (kit "Controls"): square, small caps. Primary is an ink slab with a double rule, secondary a 1.5 px ink
/// outline, danger rubric, ghost an underlined word. Two off states only (kit, N8): Disabled (cannot be used now) is a dashed rule with
/// faint text; <see cref="Spent"/> (used this fight or turn) is a solid faint rule on faded paper with the name kept. Nothing is struck
/// through. One primary per screen.
/// <see cref="OnTable"/> is for buttons placed straight on the dark table instead of on paper.</summary>
public class BzButton : Button
{
    public static readonly StyledProperty<ButtonKind> KindProperty = AvaloniaProperty.Register<BzButton, ButtonKind>(nameof(Kind), ButtonKind.Secondary);
    public static readonly StyledProperty<ButtonSize> SizeProperty = AvaloniaProperty.Register<BzButton, ButtonSize>(nameof(Size));
    public static readonly StyledProperty<bool> OnTableProperty = AvaloniaProperty.Register<BzButton, bool>(nameof(OnTable));
    public static readonly StyledProperty<bool> SpentProperty = AvaloniaProperty.Register<BzButton, bool>(nameof(Spent));

    static BzButton()
    {
        AffectsRender<BzButton>(KindProperty, SizeProperty, OnTableProperty, SpentProperty, IsEnabledProperty, IsPointerOverProperty, IsPressedProperty, IsKeyboardFocusWithinProperty);
        KindProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        SizeProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        OnTableProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        OnDarkProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        IsEnabledProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
        SpentProperty.Changed.AddClassHandler<BzButton>((b, _) => b.UpdateLook());
    }

    public BzButton() => UpdateLook();

    public ButtonKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public ButtonSize Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public static readonly StyledProperty<bool> OnDarkProperty = AvaloniaProperty.Register<BzButton, bool>(nameof(OnDark));
    /// <summary>On the dark top bar (light text), not on the linen table.</summary>
    public bool OnDark { get => GetValue(OnDarkProperty); set => SetValue(OnDarkProperty, value); }

    public bool OnTable { get => GetValue(OnTableProperty); set => SetValue(OnTableProperty, value); }

    /// <summary>Used this fight or turn: faded, name kept, not clickable.</summary>
    public bool Spent { get => GetValue(SpentProperty); set => SetValue(SpentProperty, value); }

    protected override void OnClick()
    {
        if (!Spent) base.OnClick();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateLook();
    }

    private string TextColour() => !IsEnabled ? "Disabled" : Spent ? "InkSoft" : Kind switch
    {
        ButtonKind.Primary => "Paper",   // light on the ink slab; on the linen table it stays ink (Parchment kit "Controls": On the table)
        ButtonKind.Danger => "PaperHighlight",
        ButtonKind.Ghost => OnDark ? "TopBarText" : OnTable ? "TableText" : "Ink",
        _ => OnDark ? "TopBarText" : OnTable ? "TableText" : "Ink",
    };

    private void UpdateLook()
    {
        // style priority, so a size or padding the caller sets (the stepper's square buttons) wins
        SetValue(HeightProperty, Size == ButtonSize.Small ? 34.0 : 42.0, global::Avalonia.Data.BindingPriority.Style);
        SetValue(FontSizeProperty, Size == ButtonSize.Small ? 15.0 : 17.0, global::Avalonia.Data.BindingPriority.Style);
        SetValue(PaddingProperty, Kind == ButtonKind.Ghost ? new Thickness(10, 0) : Size == ButtonSize.Small ? new Thickness(16, 0) : new Thickness(22, 0), global::Avalonia.Data.BindingPriority.Style);
        Foreground = this.Brush(TextColour());
        Classes.Set("ghost", Kind == ButtonKind.Ghost && IsEnabled && !Spent);
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        var box = new Rect(Bounds.Size);
        var hover = IsEnabled && !Spent && IsPointerOver;
        if (IsKeyboardFocusWithin && IsEnabled)
            ctx.DrawRectangle(null, new Pen(this.Brush("Gilt"), 2), box.Inflate(3));

        if (!IsEnabled)
        {
            if (Kind == ButtonKind.Ghost) return;
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#9a8b72")), 1.5, new DashStyle([3, 2], 0)), Inset(box, 0.75));
            return;
        }
        if (Spent)
        {
            if (Kind == ButtonKind.Ghost) return;
            ctx.DrawRectangle(this.Brush("PaperFaded"), new Pen(this.Brush("InkFaint"), 1), Inset(box, 0.5));
            return;
        }

        switch (Kind)
        {
            case ButtonKind.Primary:
                var ink = hover ? new SolidColorBrush(Color.Parse("#3e3024")) : this.Brush("Ink");
                ctx.DrawRectangle(ink, null, box);
                ctx.DrawRectangle(null, new Pen(hover ? this.Brush("Gilt") : new SolidColorBrush(Color.Parse("#6b5a45")), 1), Inset(box, 2.5));
                break;
            case ButtonKind.Danger:
                ctx.DrawRectangle(hover ? new SolidColorBrush(Color.Parse("#b33427")) : this.Brush("Rubric"), null, box);
                break;
            case ButtonKind.Ghost:
                break;
            default:
                if (hover)
                    ctx.DrawRectangle(OnTable ? new SolidColorBrush(Color.Parse(OnDark ? "#efe3c6" : "#2b2118"), OnDark ? 0.12 : 0.08) : new SolidColorBrush(Color.Parse("#2b2118"), 0.08), null, box);
                ctx.DrawRectangle(null, new Pen(OnDark ? this.Brush("TopBarMuted") : this.Brush("Ink"), 1.5), Inset(box, 0.75));
                break;
        }
        if (IsPressed && Kind != ButtonKind.Ghost)
            ctx.DrawRectangle(new SolidColorBrush(Colors.Black, 0.12), null, box);
    }

    private static Rect Inset(Rect r, double d) => new(r.X + d, r.Y + d, Math.Max(0, r.Width - 2 * d), Math.Max(0, r.Height - 2 * d));
}

/// <summary>Health-style bar (kit .bar): 12 px, 1 px ink box on pale paper, a hatched fill with an ink end rule, ticks at 25 %, 50 % and 75 %.</summary>
public class BzBar : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<BzBar, double>(nameof(Fraction), 1, coerce: (_, v) => Math.Clamp(v, 0, 1));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<BzBar, IBrush?>(nameof(Fill));

    static BzBar() => AffectsRender<BzBar>(FractionProperty, FillProperty);

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    /// <summary>Null picks the health colour from the fraction: verdigris above half, gilt ink above a quarter, rubric below.</summary>
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    public static string HealthColour(double fraction) => fraction > 0.5 ? "Verdigris" : fraction > 0.25 ? "GiltInk" : "Rubric";

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 200 : available.Width, Math.Min(12, available.Height));

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width; var h = Bounds.Height;
        var ink = this.Brush("Ink");
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(89, 255, 250, 235)), null, new Rect(0, 0, w, h));
        var fw = (w - 2) * Fraction;
        if (fw > 0)
        {
            var colour = Fill ?? this.Brush(HealthColour(Fraction));
            var pen = new Pen(colour, 1.5);
            using (ctx.PushClip(new Rect(1, 1, fw, h - 2)))
                for (double x = -h; x < fw + h; x += 4)
                    ctx.DrawLine(pen, new Point(1 + x, h), new Point(1 + x + h, 0));
            ctx.DrawRectangle(ink, null, new Rect(Math.Max(1, fw), 1, 1, h - 2));
        }
        foreach (var (p, a) in new[] { (0.25, 89), (0.5, 153), (0.75, 89) })
            ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)a, 43, 33, 24)), null, new Rect(Math.Round(1 + (w - 2) * p), 1, 1, h - 2));
        ctx.DrawRectangle(null, new Pen(ink, 1), new Rect(0.5, 0.5, w - 1, h - 1));
    }
}

public enum PipShape { Diamond }

/// <summary>A row of diamond pips: filled ones in <see cref="FilledBrush"/>, free ones as an outline. Diamonds are rune sockets, room
/// counts and points; Wounds never use them (<see cref="BzWoundPip"/>, D24).</summary>
public class BzPips : Control
{
    public static readonly StyledProperty<int> TotalProperty = AvaloniaProperty.Register<BzPips, int>(nameof(Total), 3);
    public static readonly StyledProperty<int> FilledProperty = AvaloniaProperty.Register<BzPips, int>(nameof(Filled));
    public static readonly StyledProperty<PipShape> ShapeProperty = AvaloniaProperty.Register<BzPips, PipShape>(nameof(Shape));
    public static readonly StyledProperty<IBrush?> FilledBrushProperty = AvaloniaProperty.Register<BzPips, IBrush?>(nameof(FilledBrush));

    private static readonly Geometry Diamond = Geometry.Parse("M6 .5 L11.5 6 L6 11.5 L.5 6 Z");

    static BzPips()
    {
        AffectsRender<BzPips>(TotalProperty, FilledProperty, ShapeProperty, FilledBrushProperty);
        AffectsMeasure<BzPips>(TotalProperty, ShapeProperty);
    }

    public int Total { get => GetValue(TotalProperty); set => SetValue(TotalProperty, value); }
    public int Filled { get => GetValue(FilledProperty); set => SetValue(FilledProperty, value); }
    public PipShape Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public IBrush? FilledBrush { get => GetValue(FilledBrushProperty); set => SetValue(FilledBrushProperty, value); }

    protected override Size MeasureOverride(Size available) => new(Math.Max(0, Total) * 11 + Math.Max(0, Total - 1) * 4, 11);

    public override void Render(DrawingContext ctx)
    {
        var on = FilledBrush ?? this.Brush("Lapis");
        var ink = this.Brush("Ink");
        for (var i = 0; i < Total; i++)
        {
            var filled = i < Filled;
            using (ctx.PushTransform(Matrix.CreateScale(11.0 / 12, 11.0 / 12) * Matrix.CreateTranslation(i * 15, 0)))
                ctx.DrawGeometry(filled ? on : null, new Pen(filled ? on : ink, 1, lineJoin: PenLineJoin.Round), Diamond);
        }
    }
}

/// <summary>Wound pips (kit "Bars and Wounds", D24): a cracked heart per Wound the hero can hold, rubric with a paper crack line when
/// the hero has it, an ink outline when not. The tooltip says what a Wound does.</summary>
public class BzWoundPip : Control
{
    public static readonly StyledProperty<int> TotalProperty = AvaloniaProperty.Register<BzWoundPip, int>(nameof(Total), 3);
    public static readonly StyledProperty<int> FilledProperty = AvaloniaProperty.Register<BzWoundPip, int>(nameof(Filled));

    public static readonly Geometry Heart = Geometry.Parse("M6 11 L1.4 6.3 A2.7 2.7 0 0 1 6 2.9 A2.7 2.7 0 0 1 10.6 6.3 Z");
    public static readonly Geometry Crack = Geometry.Parse("M6.4 3.4 L5.2 5.8 L6.9 7 L5.9 9.4");
    public const double Size = 12, Gap = 3;

    static BzWoundPip()
    {
        AffectsRender<BzWoundPip>(TotalProperty, FilledProperty);
        AffectsMeasure<BzWoundPip>(TotalProperty);
        TotalProperty.Changed.AddClassHandler<BzWoundPip>((p, _) => p.UpdateTip());
        FilledProperty.Changed.AddClassHandler<BzWoundPip>((p, _) => p.UpdateTip());
    }

    public BzWoundPip() => UpdateTip();

    public int Total { get => GetValue(TotalProperty); set => SetValue(TotalProperty, value); }
    public int Filled { get => GetValue(FilledProperty); set => SetValue(FilledProperty, value); }

    /// <summary>The tooltip and the accessible name: "Wounds 1 / 3: each lowers max HP until cured at the temple".</summary>
    public static string Tip(int filled, int total) => $"Wounds {filled} / {total}: each lowers max HP until cured at the temple";

    private void UpdateTip()
    {
        ToolTip.SetTip(this, Tip(Filled, Total));
        global::Avalonia.Automation.AutomationProperties.SetName(this, $"{Filled} / {Total} Wounds");
    }

    protected override Size MeasureOverride(Size available) => new(Math.Max(0, Total) * Size + Math.Max(0, Total - 1) * Gap, Size);

    public override void Render(DrawingContext ctx)
    {
        var ink = new Pen(this.Brush("Ink"), 1, lineJoin: PenLineJoin.Round);
        var crack = new Pen(this.Brush("Paper"), 1, lineJoin: PenLineJoin.Round);
        var rubric = this.Brush("Rubric");
        for (var i = 0; i < Total; i++)
        {
            using (ctx.PushTransform(Matrix.CreateTranslation(i * (Size + Gap), 0)))
            {
                var filled = i < Filled;
                ctx.DrawGeometry(filled ? rubric : null, ink, Heart);
                if (filled) ctx.DrawGeometry(null, crack, Crack);
            }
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
        var ink = this.Brush("Ink");
        using (ctx.PushTransform(Matrix.CreateScale(s, s)))
        {
            ctx.DrawEllipse(this.Brush("Paper"), new Pen(ink, 1.5), new Point(26, 26), 24.5, 24.5);
            ctx.DrawEllipse(null, new Pen(ink, 1), new Point(26, 26), 21, 21);
        }
        if (Icon is { } icon)
        {
            var px = IconSize(d);
            var k = px / 24;
            using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation((d - px) / 2, (d - px) / 2)))
                ctx.DrawGeometry(null, new Pen(IconBrush ?? ink, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), icon);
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
        ctx.DrawRectangle(this.Brush("Paper"), null, box);
        ctx.DrawRectangle(null, new Pen(this.Brush("Ink"), 1.5), new Rect(0.75, 0.75, 56.5, 56.5));
        var pic = new Rect(4, 4, 50, 50);
        ctx.DrawRectangle(ClassBrush ?? this.Brush("Lapis"), null, pic);
        ctx.DrawRectangle(new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromArgb(51, 255, 255, 255), 0), new GradientStop(Color.FromArgb(77, 0, 0, 0), 1) },
        }, null, pic);
        ctx.DrawRectangle(null, new Pen(this.Brush("Ink"), 1), new Rect(3.5, 3.5, 51, 51));
        var dark = new SolidColorBrush(this.ColorOf("Ink"), 0.55);
        var k = 52.0 / 54;
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(3, 3)))
        {
            ctx.DrawEllipse(dark, null, new Point(27, 21), 9.5, 9.5);
            ctx.DrawGeometry(dark, null, Bust);
        }
    }
}

public enum DividerStyle { Plain, Ornate }

/// <summary>Divider: a plain hairline, or a rule with a rubric diamond in the middle.</summary>
public class BzDivider : Control
{
    public static readonly StyledProperty<DividerStyle> StyleKindProperty = AvaloniaProperty.Register<BzDivider, DividerStyle>(nameof(StyleKind));

    static BzDivider()
    {
        AffectsRender<BzDivider>(StyleKindProperty);
        AffectsMeasure<BzDivider>(StyleKindProperty);
    }

    public DividerStyle StyleKind { get => GetValue(StyleKindProperty); set => SetValue(StyleKindProperty, value); }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 240 : available.Width, StyleKind == DividerStyle.Plain ? 1 : 10);

    public override void Render(DrawingContext ctx)
    {
        var rule = this.Brush("Rule");
        if (StyleKind == DividerStyle.Plain)
        {
            ctx.DrawRectangle(rule, null, new Rect(0, 0, Bounds.Width, 1));
            return;
        }
        // kit .div: a rule either side of a 10 px rubric diamond
        var cx = Bounds.Width / 2;
        ctx.DrawRectangle(rule, null, new Rect(0, 4.5, cx - 11, 1));
        ctx.DrawRectangle(rule, null, new Rect(cx + 11, 4.5, cx - 11, 1));
        ctx.DrawGeometry(this.Brush("Rubric"), null, Geometry.Parse($"M{cx} 0 L{cx + 5} 5 L{cx} 10 L{cx - 5} 5 Z"));
    }
}

/// <summary>The one stepper (kit "Controls", C2): "was", −, the value, +, +5 and the change, each in a fixed column so the rows of a list
/// line up. "was" and the change show only when the value differs from <see cref="Was"/>; +5 shows only when at least five steps are
/// free below <see cref="Maximum"/>. The change is signed and coloured (verdigris up, rubric down), so colour never carries it alone.</summary>
public class BzStepper : UserControl
{
    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<BzStepper, int>(nameof(Value));
    public static readonly StyledProperty<int> MinimumProperty = AvaloniaProperty.Register<BzStepper, int>(nameof(Minimum));
    public static readonly StyledProperty<int> MaximumProperty = AvaloniaProperty.Register<BzStepper, int>(nameof(Maximum), 99);
    public static readonly StyledProperty<int?> WasProperty = AvaloniaProperty.Register<BzStepper, int?>(nameof(Was));
    public static readonly StyledProperty<bool> FiveProperty = AvaloniaProperty.Register<BzStepper, bool>(nameof(Five), true);
    public static readonly StyledProperty<bool> ShowsChangeProperty = AvaloniaProperty.Register<BzStepper, bool>(nameof(ShowsChange), true);

    public const double WasWidth = 52, ValueWidth = 30, FiveWidth = 40, DeltaWidth = 30;

    private readonly TextBlock _was = new() { Width = WasWidth, FontSize = 13, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _value = new() { Width = ValueWidth, FontSize = 18, TextAlignment = TextAlignment.Center, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _delta = new() { Width = DeltaWidth, FontSize = 15, FontWeight = FontWeight.Bold, TextAlignment = TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center };

    static BzStepper()
    {
        ValueProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        MinimumProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        MaximumProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        WasProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        FiveProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
        ShowsChangeProperty.Changed.AddClassHandler<BzStepper>((s, _) => { s._was.IsVisible = s.ShowsChange; s._delta.IsVisible = s.ShowsChange; });
        IsEnabledProperty.Changed.AddClassHandler<BzStepper>((s, _) => s.Refresh());
    }

    public BzStepper()
    {
        Minus = Button("−", "Lower", -1);
        Plus = Button("+", "Raise", 1);
        PlusFive = Button("+5", "Raise by five", 5);
        PlusFive.Width = FiveWidth;
        Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _was, Minus, _value, Plus, new Border { Width = FiveWidth, Child = PlusFive }, _delta } };
        Refresh();
    }

    public BzButton Minus { get; }
    public BzButton Plus { get; }
    public BzButton PlusFive { get; }

    public int Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public int Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    /// <summary>The value before this change; null hides the "was" and change columns (they still take their room).</summary>
    public int? Was { get => GetValue(WasProperty); set => SetValue(WasProperty, value); }

    /// <summary>Whether +5 may show at all (it shows only when five steps are free).</summary>
    public bool Five { get => GetValue(FiveProperty); set => SetValue(FiveProperty, value); }

    /// <summary>False drops the "was" and change columns altogether, for a stepper with nothing to compare (a new hero), so a narrow row keeps room for its name (UI review L1).</summary>
    public bool ShowsChange { get => GetValue(ShowsChangeProperty); set => SetValue(ShowsChangeProperty, value); }

    public event EventHandler? ValueChanged;

    public bool CanDecrease => Value > Minimum;
    public bool CanIncrease => Value < Maximum;
    public bool ShowsFive => Five && Maximum - Value >= 5;

    private BzButton Button(string text, string name, int step)
    {
        var b = new BzButton { Content = text, Kind = ButtonKind.Secondary, Size = ButtonSize.Small, Width = 34, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center };
        global::Avalonia.Automation.AutomationProperties.SetName(b, name);
        b.Click += (_, _) => Step(step);
        return b;
    }

    public void Step(int delta)
    {
        var next = Math.Clamp(Value + delta, Minimum, Maximum);
        if (next == Value) return;
        Value = next;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>"+2" or "−1"; empty for no change.</summary>
    public static string Signed(int change) => change == 0 ? "" : (change > 0 ? "+" : "−") + Math.Abs(change);

    private void Refresh()
    {
        _value.Text = Value.ToString();
        Minus.IsEnabled = IsEnabled && CanDecrease;
        Plus.IsEnabled = IsEnabled && CanIncrease;
        PlusFive.IsEnabled = IsEnabled && ShowsFive;
        PlusFive.IsVisible = ShowsFive;
        var change = Was is { } was ? Value - was : 0;
        _was.Text = change != 0 ? $"was {Was}" : "";
        _was.Foreground = ShellRes.Brush("InkSoft");
        _delta.Text = Signed(change);
        _delta.Foreground = ShellRes.Brush(change > 0 ? "Verdigris" : "Rubric");
    }
}
