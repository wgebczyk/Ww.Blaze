using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

public enum FrameState { Normal, Current, Locked, Danger }

/// <summary>
/// The Parchment frame (kit "Frames"): ruled manuscript lines on vellum, drawn as geometry. Level 1 is one rule, level 2 a
/// double rule with fleurons on the corners, level 3 three rules with a fleuron, a top ornament and a bottom diamond. The state
/// changes only the colour of the rules and fleurons, plus the gilt glow for Current; Locked is dashed on faded paper. <see cref="TemplatedControl.Padding"/> is the content's own padding; the control adds the inset
/// of its lines. Fleurons hang 6 px (level 3: 8 px) outside the corners, the level 3 ornament 11 px above and its diamond 7 px below: the frame reserves that room itself (<see cref="Outset"/>), the same for every level.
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

    /// <summary>Room every frame reserves around its main border, whatever its level: the level 3 ornament hangs 11 px above, the fleurons
    /// 8 px to the sides and the diamond 7 px below. It is added to <see cref="Layoutable.Margin"/>, so the frame's own size (Width, Height) is
    /// still the main border, a parent sized to its frames never clips an ornament, and frames of different levels placed side by side
    /// (or stacked) have their main borders on the same lines.</summary>
    public static readonly Thickness Outset = new(8, 11, 8, 8);

    private static Thickness WithOutset(Thickness m) => new(m.Left + Outset.Left, m.Top + Outset.Top, m.Right + Outset.Right, m.Bottom + Outset.Bottom);

    static BzFrame()
    {
        MarginProperty.OverrideMetadata<BzFrame>(new StyledPropertyMetadata<Thickness>(default, coerce: (_, m) => WithOutset(m)));
        AffectsRender<BzFrame>(LevelProperty, StateProperty);
        LevelProperty.Changed.AddClassHandler<BzFrame>((f, _) => f.UpdateInner());
        PaddingProperty.Changed.AddClassHandler<BzFrame>((f, _) => f.UpdateInner());
    }

    public BzFrame()
    {
        Margin = default; // runs the coercion, so the reserved room is there when no margin is set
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

    /// <summary>Rule colours of a level: the outer line (and fleurons), the middle line (level 3), the innermost rule.</summary>
    private (IBrush Outer, IBrush Inner) Lines(int level)
    {
        var rule = this.Brush("Rule");
        return State switch
        {
            FrameState.Current => level == 1 ? (this.Brush("Gilt"), this.Brush("Gilt")) : (new SolidColorBrush(Color.Parse("#7a5410")), new SolidColorBrush(Color.Parse("#a8801f"))),   // kit .f2.is-current: dark gilt outside, gilt inside
            FrameState.Danger => (this.Brush("Rubric"), level == 1 ? this.Brush("Rubric") : new SolidColorBrush(this.ColorOf("Rubric"), 0.6)),
            FrameState.Locked => (this.Brush("InkFaint"), this.Brush("InkFaint")),
            _ => (level == 1 ? rule : this.Brush("Ink"), rule),
        };
    }

    private static readonly Geometry Fleuron = Geometry.Parse("M7 0 L9 5 L14 7 L9 9 L7 14 L5 9 L0 7 L5 5 Z");
    private static readonly Geometry Lozenge = Geometry.Parse("M7 0 L14 7 L7 14 L0 7 Z");
    private static readonly Geometry OrnamentLines = Geometry.Parse("M12 11 H46 M74 11 H108");
    private static readonly Geometry OrnamentCentre = Geometry.Parse("M60 1 L70 11 L60 21 L50 11 Z");
    private static readonly Geometry OrnamentSide = Geometry.Parse("M41 8 L44 11 L41 14 L38 11 Z M79 8 L82 11 L79 14 L76 11 Z");

    /// <summary>Line layers of a level as insets from the outer edge, outer first (1 px each, 3 px apart).</summary>
    public static double[] LinesOf(int level) => level switch { 1 => [0], 2 => [0, 4], _ => [0, 4, 8] };

    private static Rect Line(Rect box, double inset) => new(box.X + inset + 0.5, box.Y + inset + 0.5, Math.Max(0, box.Width - 2 * inset - 1), Math.Max(0, box.Height - 2 * inset - 1));

    public override void Render(DrawingContext ctx)
    {
        var level = Level;
        var box = new Rect(Bounds.Size);
        if (box.Width < 2 * InsetOf(level) || box.Height < 2 * InsetOf(level)) return;

        var (outer, inner) = Lines(level);
        var locked = State == FrameState.Locked;
        var fill = locked ? this.Brush("PaperFaded") : this.Brush("PanelGradient");

        // Shadow or glow first, then the paper over the whole shape (the gaps between rules are paper too).
        BoxShadows shadow = default;
        if (State == FrameState.Current)
        {
            if (level == 1) shadow = new BoxShadows(new BoxShadow { Blur = 8, Color = Color.FromArgb(0x8c, 0xc9, 0x96, 0x28) });
            else if (level == 2)   // kit: 0 0 0 2px #c9962a, 0 0 22px 4px rgba(226,170,40,.85), 0 4px 14px rgba(70,45,20,.3)
                shadow = new BoxShadows(new BoxShadow { Blur = 22, Spread = 4, Color = Color.FromArgb(0xd9, 226, 170, 40) },
                    [new BoxShadow { Spread = 2, Color = Color.FromRgb(0xc9, 0x96, 0x2a) }, new BoxShadow { OffsetY = 4, Blur = 14, Color = Color.FromArgb(0x4d, 70, 45, 20) }]);
            else   // level 3: 0 0 14px rgba(201,150,40,.5), 0 18px 40px rgba(0,0,0,.5)
                shadow = new BoxShadows(new BoxShadow { Blur = 14, Color = Color.FromArgb(0x80, 201, 150, 40) }, [new BoxShadow { OffsetY = 18, Blur = 40, Color = Color.FromArgb(0x80, 0, 0, 0) }]);
        }
        else if (level == 3)
            shadow = new BoxShadows(new BoxShadow { OffsetY = 18, Blur = 40, Color = Color.FromArgb(0x80, 0, 0, 0) });
        else if (level == 2)
            shadow = new BoxShadows(new BoxShadow { OffsetY = 4, Blur = 14, Color = Color.FromArgb(0x47, 70, 45, 20) });   // the kit's .f2 drop shadow: warm, soft
        ctx.DrawRectangle(Brushes.Transparent, null, box, 0, 0, shadow);
        // Paper sits inside the innermost gap only: a level 2 frame's gap between its two rules is the table showing through
        // (kit CSS: .f2 has no background, .in has), a level 3's inner gap is paper (.mid). Level 1 is paper throughout.
        var paperInset = level switch { 1 => 0.0, 2 => 4.0, _ => 4.0 };
        var paperRect = new Rect(box.X + paperInset, box.Y + paperInset, box.Width - 2 * paperInset, box.Height - 2 * paperInset);
        ctx.DrawRectangle(fill, null, paperRect);
        if (level >= 2 && !locked) DrawVignette(ctx, paperRect, State == FrameState.Current ? Color.FromArgb(0x52, 214, 160, 40) : Color.FromArgb(0x38, 120, 82, 30), State == FrameState.Current ? 46 : 34);

        var lines = LinesOf(level);
        for (var i = 0; i < lines.Length; i++)
        {
            var last = i == lines.Length - 1;
            IBrush brush = i == 0 ? outer : last ? inner : outer;
            var thick = level == 1 && State == FrameState.Current ? 1.5 : 1;
            var pen = new Pen(brush, thick, locked ? new DashStyle([3, 2], 0) : null);
            ctx.DrawRectangle(null, pen, Line(box, lines[i]));
        }

        if (level >= 2) DrawFleurons(ctx, box, level, outer, fill);
        if (level == 3) DrawOrnament(ctx, box, outer, fill);
    }

    /// <summary>The kit's paper edge (an inset warm shadow, `inset 0 0 40px rgba(120,82,30,.25)`): the paper darkens toward its rim. Four soft strips along the edges, 34 px deep.</summary>
    private static void DrawVignette(DrawingContext ctx, Rect r, Color edge, double depth)
    {
        double d = Math.Min(depth, Math.Min(r.Width, r.Height) / 2);
        var none = Color.FromArgb(0, edge.R, edge.G, edge.B);
        IBrush G(RelativePoint from, RelativePoint to) => new LinearGradientBrush { StartPoint = from, EndPoint = to, GradientStops = { new GradientStop(edge, 0), new GradientStop(none, 1) } };
        ctx.DrawRectangle(G(new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative)), null, new Rect(r.X, r.Y, r.Width, d));
        ctx.DrawRectangle(G(new RelativePoint(0, 1, RelativeUnit.Relative), new RelativePoint(0, 0, RelativeUnit.Relative)), null, new Rect(r.X, r.Bottom - d, r.Width, d));
        ctx.DrawRectangle(G(new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 0, RelativeUnit.Relative)), null, new Rect(r.X, r.Y + d, d, Math.Max(0, r.Height - 2 * d)));
        ctx.DrawRectangle(G(new RelativePoint(1, 0, RelativeUnit.Relative), new RelativePoint(0, 0, RelativeUnit.Relative)), null, new Rect(r.Right - d, r.Y + d, d, Math.Max(0, r.Height - 2 * d)));
    }

    private void DrawFleurons(DrawingContext ctx, Rect box, int level, IBrush line, IBrush fill)
    {
        double size = level == 3 ? 18 : 14, off = level == 3 ? 8 : 6;
        var k = size / 14;
        var paper = State == FrameState.Locked ? this.Brush("PaperFaded") : this.Brush("Paper");
        var pen = new Pen(line, 1.2);
        var dot = line;
        void At(double x, double y)
        {
            using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(x, y)))
            {
                ctx.DrawGeometry(paper, pen, Fleuron);
                ctx.DrawEllipse(dot, null, new Point(7, 7), 1.6, 1.6);
            }
        }
        At(box.Left - off, box.Top - off);
        At(box.Right + off - size, box.Top - off);
        At(box.Left - off, box.Bottom + off - size);
        At(box.Right + off - size, box.Bottom + off - size);
    }

    private void DrawOrnament(DrawingContext ctx, Rect box, IBrush line, IBrush fill)
    {
        var paper = this.Brush("Paper");
        var pen = new Pen(line, 1.2);
        using (ctx.PushTransform(Matrix.CreateTranslation(box.Center.X - 60, box.Top - 11)))
        {
            ctx.DrawGeometry(null, pen, OrnamentLines);
            ctx.DrawGeometry(paper, pen, OrnamentCentre);
            ctx.DrawEllipse(this.Brush("Rubric"), null, new Point(60, 11), 2.6, 2.6);
            ctx.DrawGeometry(line, null, OrnamentSide);
        }
        using (ctx.PushTransform(Matrix.CreateTranslation(box.Center.X - 7, box.Bottom - 7)))
            ctx.DrawGeometry(paper, pen, Lozenge);
    }
}
