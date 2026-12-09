using Avalonia.Layout;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

public enum StatusKind { Slowed, Immobilized, Dazed, Weakened, Stunned, Blinded, Dominated, Marked }

/// <summary>The eight status icons (StatusIcons board): one-stroke paths on a 24 px grid, shape and colour together.</summary>
public static class StatusCatalog
{
    private static readonly (string Id, string Path, string Colour)[] Table =
    [
        ("slowed", "M9 3 H14 V10 C14 12.5 17 12.5 19.5 15 V18 H7 V13 L9 10 Z M4 21 H21", Palette.Hex.StatusCyan),
        ("immobilized", "M12 6.5 a1.8 1.8 0 1 0 .01 0 M12 8.5 V20 M7 12 H17 M5 15 C6 19 9 20 12 20 C15 20 18 19 19 15", Palette.Hex.StatusCyan),
        ("dazed", "M12 12 m0 0 a1.6 1.6 0 0 1 3.2 0 a3.2 3.2 0 0 1 -6.4 0 a4.8 4.8 0 0 1 9.6 0 a6.4 6.4 0 0 1 -12.8 0", Palette.Hex.GiltBright),
        ("weakened", "M12 4 V16 M6 11 L12 17 L18 11 M6 21 H18", Palette.Hex.StatusRed),
        ("stunned", "M13 3 L6 13 H11 L10 21 L18 10 H13 Z", Palette.Hex.GiltBright),
        ("blinded", "M2 12 C5 6 19 6 22 12 C19 18 5 18 2 12 Z M12 9.5 a2.5 2.5 0 1 0 .01 0 M4 20 L20 4", Palette.Hex.StatusGrey),
        ("dominated", "M12 3 V9 M6 3 V8 M18 3 V8 M4 12 H20 L17 21 H7 Z", Palette.Hex.StatusViolet),
        ("marked", "M9 12 a3 3 0 1 0 6 0 a3 3 0 1 0 -6 0 M12 3 V7 M12 17 V21 M3 12 H7 M17 12 H21", Palette.Hex.StatusOrange),
    ];

    private static readonly Geometry[] Geometries = Table.Select(t => Geometry.Parse(t.Path)).ToArray();

    public static string Id(StatusKind k) => Table[(int)k].Id;
    public static Geometry Icon(StatusKind k) => Geometries[(int)k];
    public static Color Colour(StatusKind k) => Color.Parse(Table[(int)k].Colour);
    public static string Name(StatusKind k) => UiStrings.Get($"status.{Id(k)}.name");
    public static string HoverId(StatusKind k) => $"status.{Id(k)}";
}

/// <summary>Pure layout rule of the status row: icon and name while they fit; otherwise icons only; more than six statuses
/// show the first five icons and "+N".</summary>
public static class StatusRowLayout
{
    public const int MaxShown = 6;
    public const double Gap = 6;
    public const double IconOnlyWidth = 21; // 15 px icon + 3 px padding each side

    public readonly record struct Result(bool ShowNames, int Visible, int Overflow);

    /// <param name="namedWidths">Width of each status as icon plus name.</param>
    public static Result Decide(IReadOnlyList<double> namedWidths, double available)
    {
        var n = namedWidths.Count;
        if (n > MaxShown) return new Result(false, MaxShown - 1, n - (MaxShown - 1));
        var total = namedWidths.Sum() + Gap * Math.Max(0, n - 1);
        return new Result(total <= available, n, 0);
    }
}

/// <summary>One status: icon, optionally followed by its name with a 1 px underline in the status colour. Always hoverable.</summary>
public sealed class BzStatusChip : Control
{
    public const double IconSize = 15;
    public const double Pad = 3;
    private const double NameGap = 5;

    public static readonly StyledProperty<StatusKind> KindProperty = AvaloniaProperty.Register<BzStatusChip, StatusKind>(nameof(Kind));
    public static readonly StyledProperty<bool> ShowNameProperty = AvaloniaProperty.Register<BzStatusChip, bool>(nameof(ShowName), true);

    static BzStatusChip()
    {
        AffectsRender<BzStatusChip>(KindProperty, ShowNameProperty);
        AffectsMeasure<BzStatusChip>(KindProperty, ShowNameProperty);
        KindProperty.Changed.AddClassHandler<BzStatusChip>((c, _) => Hover.SetTip(c, StatusCatalog.HoverId(c.Kind)));
    }

    public BzStatusChip() => Hover.SetTip(this, StatusCatalog.HoverId(Kind));

    public StatusKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public bool ShowName { get => GetValue(ShowNameProperty); set => SetValue(ShowNameProperty, value); }

    private FormattedText Label()
    {
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(StatusCatalog.Name(Kind), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyle.Italic), 13, this.Brush("StatusText"));
    }

    /// <summary>Width as icon and name; used by the row to decide whether names fit.</summary>
    public double NamedWidth() => Pad * 2 + IconSize + NameGap + Label().Width;

    protected override Size MeasureOverride(Size available) =>
        new(ShowName ? NamedWidth() : Pad * 2 + IconSize, 20);

    public override void Render(DrawingContext ctx)
    {
        // A control is hit only where it draws: fill the whole box transparently so the tip shows anywhere on the chip, not just on the glyph or letters.
        ctx.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        var colour = new SolidColorBrush(StatusCatalog.Colour(Kind));
        var k = IconSize / 24;
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(Pad, (Bounds.Height - IconSize) / 2)))
            ctx.DrawGeometry(null, new Pen(colour, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), StatusCatalog.Icon(Kind));
        if (!ShowName) return;
        var label = Label();
        ctx.DrawText(label, new Point(Pad + IconSize + NameGap, (Bounds.Height - label.Height) / 2));
        ctx.DrawRectangle(colour, null, new Rect(0, Bounds.Height - 1, Bounds.Width, 1));
    }
}

/// <summary>The status row under a hero's portrait (see <see cref="StatusRowLayout"/>).</summary>
public sealed class BzStatusRow : Panel
{
    public static readonly StyledProperty<IReadOnlyList<StatusKind>> StatusesProperty =
        AvaloniaProperty.Register<BzStatusRow, IReadOnlyList<StatusKind>>(nameof(Statuses), Array.Empty<StatusKind>());

    private readonly TextBlock _more = new() { Classes = { "status" }, VerticalAlignment = VerticalAlignment.Center };

    static BzStatusRow()
    {
        AffectsMeasure<BzStatusRow>(StatusesProperty);
        StatusesProperty.Changed.AddClassHandler<BzStatusRow>((r, _) => r.Rebuild());
    }

    public IReadOnlyList<StatusKind> Statuses { get => GetValue(StatusesProperty); set => SetValue(StatusesProperty, value); }

    /// <summary>The layout chosen at the last measure, for tests.</summary>
    public StatusRowLayout.Result Layout { get; private set; }

    private void Rebuild()
    {
        Children.Clear();
        foreach (var s in Statuses) Children.Add(new BzStatusChip { Kind = s });
        Children.Add(_more);
    }

    protected override Size MeasureOverride(Size available)
    {
        var chips = Children.OfType<BzStatusChip>().ToList();
        Layout = StatusRowLayout.Decide(chips.Select(c => c.NamedWidth()).ToList(), available.Width);
        double x = 0;
        for (var i = 0; i < chips.Count; i++)
        {
            var show = i < Layout.Visible;
            chips[i].IsVisible = show;
            chips[i].ShowName = Layout.ShowNames;
            if (!show) continue;
            chips[i].Measure(Size.Infinity);
            x += chips[i].DesiredSize.Width + StatusRowLayout.Gap;
        }
        _more.IsVisible = Layout.Overflow > 0;
        _more.Text = $"+{Layout.Overflow}";
        if (Layout.Overflow > 0)
        {
            _more.Measure(Size.Infinity);
            x += _more.DesiredSize.Width;
        }
        else x = Math.Max(0, x - StatusRowLayout.Gap);
        return new Size(x, 20);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            child.Arrange(new Rect(x, 0, child.DesiredSize.Width, finalSize.Height));
            x += child.DesiredSize.Width + StatusRowLayout.Gap;
        }
        return finalSize;
    }
}
