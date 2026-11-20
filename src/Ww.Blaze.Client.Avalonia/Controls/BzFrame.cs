using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

public enum FrameState { Normal, Current, Locked, Danger }

/// <summary>
/// The Illuminated frame (DSFrames): nested shapes with scooped corners, drawn as geometry. Level 1 is one line, level 2 a
/// double line with corner diamonds, level 3 a triple line with an ornament on the top edge. The state changes only line,
/// diamond and fill colours. <see cref="TemplatedControl.Padding"/> is the content's own padding; the control adds the inset
/// of its lines. Level 3 draws its top ornament 8 px above and its bottom diamond 3 px below the control, so leave that room.
/// </summary>
public class BzFrame : ContentControl
{
    public static readonly StyledProperty<int> LevelProperty =
        AvaloniaProperty.Register<BzFrame, int>(nameof(Level), 2, coerce: (_, v) => Math.Clamp(v, 1, 3));

    public static readonly StyledProperty<FrameState> StateProperty =
        AvaloniaProperty.Register<BzFrame, FrameState>(nameof(State));

    public static readonly DirectProperty<BzFrame, Thickness> InnerPaddingProperty =
        AvaloniaProperty.RegisterDirect<BzFrame, Thickness>(nameof(InnerPadding), o => o.InnerPadding);

    private Thickness _innerPadding;

    static BzFrame()
    {
        AffectsRender<BzFrame>(LevelProperty, StateProperty);
        LevelProperty.Changed.AddClassHandler<BzFrame>((f, _) => f.UpdateInner());
        PaddingProperty.Changed.AddClassHandler<BzFrame>((f, _) => f.UpdateInner());
    }

    public BzFrame()
    {
        ClipToBounds = false; // the Current glow and the level 3 ornament draw outside the bounds
        UpdateInner();
    }

    public int Level { get => GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public FrameState State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }

    /// <summary>Padding plus the inset of the lines; what the content presenter uses.</summary>
    public Thickness InnerPadding => _innerPadding;

    /// <summary>Distance from the outer edge to the inside of the innermost line (1, 5 or 9 px).</summary>
    public static double InsetOf(int level) => level switch { 1 => 1, 2 => 5, _ => 9 };

    private void UpdateInner()
    {
        var i = InsetOf(Level);
        var p = Padding;
        SetAndRaise(InnerPaddingProperty, ref _innerPadding, new Thickness(p.Left + i, p.Top + i, p.Right + i, p.Bottom + i));
    }

    // -- colours by state -------------------------------------------------------------------------------------------

    private sealed record Palette(string Outer, string Inner, bool FlatFill);

    private static Palette PaletteFor(int level, FrameState s) => s switch
    {
        FrameState.Current => new("Ember", "GoldLine", false),
        FrameState.Locked => new("Line", "Hairline", true),
        FrameState.Danger => new("Red", "DangerLine", false),
        _ => new(level == 1 ? "GoldLine" : "Gold", "GoldLine", false),
    };

    private IBrush Brush(string name) =>
        this.TryFindResource($"Bz{name}Brush", ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Magenta;

    // -- geometry ----------------------------------------------------------------------------------------------------

    /// <summary>Rectangle inset by <paramref name="inset"/> with each corner cut by a circle of radius <paramref name="r"/>
    /// centred on that corner (the CSS radial-gradient mask the boards use).</summary>
    public static StreamGeometry Scooped(Rect box, double inset, double r)
    {
        var x = box.X + inset; var y = box.Y + inset;
        var w = box.Width - 2 * inset; var h = box.Height - 2 * inset;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            var size = new Size(r, r);
            c.BeginFigure(new Point(x + r, y), true);
            c.LineTo(new Point(x + w - r, y));
            c.ArcTo(new Point(x + w, y + r), size, 0, false, SweepDirection.CounterClockwise);
            c.LineTo(new Point(x + w, y + h - r));
            c.ArcTo(new Point(x + w - r, y + h), size, 0, false, SweepDirection.CounterClockwise);
            c.LineTo(new Point(x + r, y + h));
            c.ArcTo(new Point(x, y + h - r), size, 0, false, SweepDirection.CounterClockwise);
            c.LineTo(new Point(x, y + r));
            c.ArcTo(new Point(x + r, y), size, 0, false, SweepDirection.CounterClockwise);
            c.EndFigure(true);
        }
        return g;
    }

    /// <summary>The line layers of a level: inset from the outer edge and scoop radius of each 1 px line, outer first.</summary>
    public static (double Inset, double Radius)[] LinesOf(int level) => level switch
    {
        1 => [(0, 9)],
        2 => [(0, 14), (4, 10)],
        _ => [(0, 22), (4, 18), (8, 14)],
    };

    /// <summary>Radius of the fill shape (inside the innermost line).</summary>
    public static double FillRadius(int level) => level switch { 1 => 8, 2 => 9, _ => 13 };

    /// <summary>Gap shapes painted in the gap colour: (inset, radius).</summary>
    public static (double Inset, double Radius)[] GapsOf(int level) => level switch
    {
        1 => [],
        2 => [(1, 13)],
        _ => [(1, 21), (5, 17)],
    };

    private static readonly Geometry CornerDiamond = Geometry.Parse("M3.5 0 L7 3.5 L3.5 7 L0 3.5 Z");
    private static readonly Geometry OrnamentLines = Geometry.Parse("M10 8 H38 M58 8 H86");
    private static readonly Geometry OrnamentDiamonds =
        Geometry.Parse("M48 1 L55 8 L48 15 L41 8 Z M33 5 L36 8 L33 11 L30 8 Z M63 5 L66 8 L63 11 L60 8 Z");

    public override void Render(DrawingContext ctx)
    {
        var level = Level;
        var pal = PaletteFor(level, State);
        var box = new Rect(Bounds.Size);
        if (box.Width < 2 * InsetOf(level) || box.Height < 2 * InsetOf(level)) return;

        var outer = Brush(pal.Outer);
        var inner = Brush(pal.Inner);
        var gap = Brush("FrameGap");

        // Current: ember glow around the shape (the boards' CSS glow), drawn first so the frame covers its inner half.
        if (State == FrameState.Current)
        {
            var glow = new BoxShadows(new BoxShadow { Blur = 14, Spread = 0, Color = Color.FromArgb(0x59, 0xe8, 0x7b, 0x2c) });
            ctx.DrawRectangle(gap, null, new RoundedRect(box, LinesOf(level)[0].Radius), glow);
        }

        // Gaps (levels 2 and 3) are painted in the gap colour so the lines read as separate filets.
        foreach (var (inset, r) in GapsOf(level))
            ctx.DrawGeometry(gap, null, Scooped(box, inset, r));

        // Fill inside the innermost line.
        ctx.DrawGeometry(pal.FlatFill ? Brush("LockedFill") : Brush("PanelGradient"), null,
            Scooped(box, InsetOf(level), FillRadius(level)));

        // Lines: 1 px strokes centred half a pixel inside their shape's edge.
        var lines = LinesOf(level);
        for (var i = 0; i < lines.Length; i++)
        {
            var (inset, r) = lines[i];
            ctx.DrawGeometry(null, new Pen(i == 0 ? outer : inner, 1), Scooped(box, inset + 0.5, Math.Max(0, r - 0.5)));
        }

        if (level >= 2) DrawDiamonds(ctx, box, level, outer);
        if (level == 3) DrawOrnament(ctx, box, outer, gap);
    }

    private static void DrawDiamonds(DrawingContext ctx, Rect box, int level, IBrush brush)
    {
        double size = level == 3 ? 10 : 7, off = level == 3 ? 4 : 2;
        var s = size / 7;
        void At(double x, double y)
        {
            using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(x, y)))
                ctx.DrawGeometry(brush, null, CornerDiamond);
        }
        At(box.Left + off, box.Top + off);
        At(box.Right - off - size, box.Top + off);
        At(box.Left + off, box.Bottom - off - size);
        At(box.Right - off - size, box.Bottom - off - size);
    }

    private static void DrawOrnament(DrawingContext ctx, Rect box, IBrush brush, IBrush gap)
    {
        // 96 × 16 ornament centred on the top edge, 8 px above it.
        using (ctx.PushTransform(Matrix.CreateTranslation(box.Center.X - 48, box.Top - 8)))
        {
            ctx.DrawRectangle(gap, null, new Rect(6, 2, 84, 12));
            ctx.DrawGeometry(null, new Pen(brush, 1), OrnamentLines);
            ctx.DrawGeometry(brush, null, OrnamentDiamonds);
        }
        // 7 px diamond centred on the bottom edge, 3 px below it.
        using (ctx.PushTransform(Matrix.CreateTranslation(box.Center.X - 3.5, box.Bottom - 3)))
            ctx.DrawGeometry(brush, null, CornerDiamond);
    }
}
