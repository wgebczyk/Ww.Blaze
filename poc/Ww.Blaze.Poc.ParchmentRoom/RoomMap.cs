using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Ww.Blaze.Poc.ParchmentRoom;

internal enum Side { Ally, Enemy }

internal sealed record Unit(string Letter, string Name, int C, int R, Side Side, Color Edge, bool Active = false, string? Hp = null);

/// <summary>The Try 2 "Room" board: ink on vellum, even light in the room, only the doors' stubs outside it, leaning like a tabletop.
/// Drawn in the board's own 1240 x 900 coordinates (60 px tiles would be too big: 56 px, room origin 284,104) so numbers can be read straight off the HTML.</summary>
internal sealed class RoomMap : Control
{
    public const double Tile = 56, OX = 284, OY = 104;
    public const int N = 12;                                   // room incl. wall ring
    public const double MapW = 1240, MapH = 900;

    // board tokens
    static readonly Color Ground = Color.Parse("#e8dbbb"), Floor = Color.Parse("#f1e6cb"), Ink = Color.Parse("#2b2118"), InkSoft = Color.Parse("#5a4a38"),
        Paper = Color.Parse("#efe3c6"), Blue = Color.Parse("#2f4a7a"), Red = Color.Parse("#9e2a1f"), Gilt = Color.Parse("#a8801f"), Green = Color.Parse("#3f6b4e"),
        WallBase = Color.Parse("#cdbb93"), Lintel = Color.Parse("#9c8358"), Label = Color.Parse("#efe3c6");

    public static readonly StyledProperty<double> TiltProperty = AvaloniaProperty.Register<RoomMap, double>(nameof(Tilt), 30);
    public static readonly StyledProperty<double> ShadowProperty = AvaloniaProperty.Register<RoomMap, double>(nameof(Shadow), 55);
    public static readonly StyledProperty<double> WallHeightProperty = AvaloniaProperty.Register<RoomMap, double>(nameof(WallHeight), 16);
    public static readonly StyledProperty<bool> PowerModeProperty = AvaloniaProperty.Register<RoomMap, bool>(nameof(PowerMode));
    /// <summary>A power (Withering Wave) is held: point at a creature and the board shows the walk to the nearest tile with a clear shot, then the shot as an arc.</summary>
    public bool PowerMode { get => GetValue(PowerModeProperty); set => SetValue(PowerModeProperty, value); }
    public const double Range = 5;
    public const string PowerName = "Withering Wave";
    public double Tilt { get => GetValue(TiltProperty); set => SetValue(TiltProperty, value); }
    /// <summary>Wall and pillar height in map px (a token is half of it). On screen it shows as height x sin(tilt).</summary>
    public double WallHeight { get => GetValue(WallHeightProperty); set => SetValue(WallHeightProperty, value); }
    public double Shadow { get => GetValue(ShadowProperty); set => SetValue(ShadowProperty, value); }

    static readonly (int c, int r)[] Pillars = [(6, 5), (6, 6)];
    static readonly Unit[] Units =
    [
        new("I", "Isolde", 2, 4, Side.Ally, Blue, Active: true),
        new("K", "Kess", 2, 5, Side.Ally, Green),
        new("B", "Brann", 3, 6, Side.Ally, Gilt),
        new("O", "Orm", 4, 3, Side.Ally, Gilt),
        new("", "Cinder Brute", 8, 4, Side.Enemy, Red, Hp: "52/75"),
        new("", "Ash Acolyte", 9, 6, Side.Enemy, Red),
    ];
    const int MoveBudget = 7;

    private readonly int[,] _dist = new int[N, N];
    private readonly (int c, int r)[,] _from = new (int, int)[N, N];
    private (int c, int r) _target = (5, 6);
    private (int c, int r)? _hover;
    private readonly Unit _mover = Units[0];

    static RoomMap()
    {
        AffectsRender<RoomMap>(ShadowProperty, TiltProperty, WallHeightProperty, PowerModeProperty);
        PowerModeProperty.Changed.AddClassHandler<RoomMap>((m, _) => { m._plan = null; m._lock = false; m._hover = null; });
    }

    public RoomMap()
    {
        Width = MapW; Height = MapH;
        Flood();
    }

    // ───────── oblique "tabletop" projection ─────────
    // Ground points are squashed vertically by cos(tilt) about the room's lower middle. Something `h` px tall is the same shape lifted on screen by h * sin(tilt);
    // inside a Ground() transform that is a translation of -lift / cos. Text and glyphs on standing things are counter-scaled (Upright) so they stay round.
    const double PivotY = MapH * 0.55;
    private double Cos => Math.Cos(Tilt * Math.PI / 180);
    private double Sin => Math.Sin(Tilt * Math.PI / 180);
    private Matrix GroundM() => Matrix.CreateTranslation(0, -PivotY) * Matrix.CreateScale(1, Cos) * Matrix.CreateTranslation(0, PivotY);
    private Matrix Lift(double screenPx) => Matrix.CreateTranslation(0, -screenPx / Cos);
    private Matrix Upright(Point p) => Matrix.CreateTranslation(-p.X, -p.Y) * Matrix.CreateScale(1, 1 / Cos) * Matrix.CreateTranslation(p.X, p.Y);

    /// <summary>Map (ground) point to this control's coordinates, and back: what pointer hit-testing and the headless hover need.</summary>
    public Point GroundToLocal(Point g) => new(g.X, PivotY + (g.Y - PivotY) * Cos);
    private Point LocalToGround(Point l) => new(l.X, PivotY + (l.Y - PivotY) / Cos);

    public static Point TileCentre(int c, int r) => new(OX + Tile * c + Tile / 2, OY + Tile * r + Tile / 2);

    // ───────── movement: 8-way flood from the mover, one step each (diagonals too), units and pillars block ─────────

    private bool Blocked(int c, int r) => c < 1 || r < 1 || c > N - 2 || r > N - 2 || Pillars.Contains((c, r)) || Units.Any(u => u != _mover && u.C == c && u.R == r);

    private void Flood()
    {
        for (int c = 0; c < N; c++) for (int r = 0; r < N; r++) _dist[c, r] = int.MaxValue;
        var q = new Queue<(int c, int r)>();
        _dist[_mover.C, _mover.R] = 0; q.Enqueue((_mover.C, _mover.R));
        while (q.Count > 0)
        {
            var (c, r) = q.Dequeue();
            for (int dc = -1; dc <= 1; dc++) for (int dr = -1; dr <= 1; dr++)
            {
                int nc = c + dc, nr = r + dr;
                if ((dc == 0 && dr == 0) || Blocked(nc, nr) || _dist[nc, nr] != int.MaxValue) continue;
                _dist[nc, nr] = _dist[c, r] + 1; _from[nc, nr] = (c, r); q.Enqueue((nc, nr));
            }
        }
    }

    private List<(int c, int r)> PathTo((int c, int r) t)
    {
        var p = new List<(int, int)>();
        if (_dist[t.c, t.r] is int.MaxValue or 0) return p;
        for (var cur = t; cur != (_mover.C, _mover.R); cur = _from[cur.c, cur.r]) p.Add(cur);
        p.Reverse();
        return p;
    }

    private (int c, int r)? TileAt(Point p)
    {
        int c = (int)Math.Floor((p.X - OX) / Tile), r = (int)Math.Floor((p.Y - OY) / Tile);
        return c is >= 0 and < N && r is >= 0 and < N ? (c, r) : null;
    }

    /// <summary>What using the power on <see cref="Foe"/> would do: where to stand (the cheapest reachable tile within range and with a clear line), the walk there, and whether any such tile exists.</summary>
    private sealed record Plan(Unit Foe, (int c, int r) From, List<(int c, int r)> Path, bool Ok);
    private Plan? _plan;
    private bool _lock;

    private static double Dist((int c, int r) a, (int c, int r) b) => Math.Sqrt((a.c - b.c) * (a.c - b.c) + (a.r - b.r) * (a.r - b.r));

    /// <summary>Clear line between two tile centres: no pillar on the way (walls bound the room, so only pillars can block).</summary>
    private static bool Clear((int c, int r) a, (int c, int r) b)
    {
        int steps = Math.Max(Math.Abs(a.c - b.c), Math.Abs(a.r - b.r)) * 4;
        for (int i = 1; i < steps; i++)
        {
            double t = (double)i / steps;
            var cell = ((int)Math.Round(a.c + (b.c - a.c) * t), (int)Math.Round(a.r + (b.r - a.r) * t));
            if (cell != a && cell != b && Pillars.Contains(cell)) return false;
        }
        return true;
    }

    private Plan MakePlan(Unit foe)
    {
        (int c, int r)? best = null; double bestD = 0;
        for (int c = 1; c < N - 1; c++) for (int r = 1; r < N - 1; r++)
        {
            if (_dist[c, r] > MoveBudget) continue;
            var d = Dist((c, r), (foe.C, foe.R));
            if (d > Range || !Clear((c, r), (foe.C, foe.R))) continue;
            // fewest steps first; among equals stand as far from the target as the range allows
            if (best is not { } b || _dist[c, r] < _dist[b.c, b.r] || (_dist[c, r] == _dist[b.c, b.r] && d > bestD)) { best = (c, r); bestD = d; }
        }
        return best is { } f ? new Plan(foe, f, PathTo(f), true) : new Plan(foe, (_mover.C, _mover.R), [], false);
    }

    private Unit? FoeAt(Point local)
    {
        if (TileAt(LocalToGround(local)) is not { } t) return null;
        return Units.FirstOrDefault(u => u.Side == Side.Enemy && u.C == t.c && u.R == t.r);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (PowerMode)
        {
            if (_lock) return;
            var foe = FoeAt(e.GetPosition(this));
            if (foe?.Name != _plan?.Foe.Name) { _plan = foe is null ? null : MakePlan(foe); InvalidateVisual(); }
            return;
        }
        var t = TileAt(LocalToGround(e.GetPosition(this)));
        var ok = t is { } x && !Blocked(x.c, x.r) && _dist[x.c, x.r] is > 0 and <= MoveBudget;
        var next = ok ? t : null;
        if (next != _hover) { _hover = next; InvalidateVisual(); }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        if (PowerMode) { if (!_lock) _plan = null; } else _hover = null;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed) { PowerMode = false; return; }   // cancel goes back to moving
        if (PowerMode)
        {
            var foe = FoeAt(e.GetPosition(this));
            _lock = foe is not null && _plan is { Ok: true };
            if (foe is null) _plan = null;
            InvalidateVisual();
            return;
        }
        if (_hover is { } h) { _target = h; InvalidateVisual(); }
    }

    // ───────── drawing ─────────

    static IBrush B(Color c, double a = 1) => new SolidColorBrush(c, a);
    static Pen P(Color c, double w, double a = 1, DashStyle? dash = null) => new(B(c, a), w, dash);
    static Rect Tr(int c, int r, int w = 1, int h = 1) => new(OX + Tile * c, OY + Tile * r, Tile * w, Tile * h);

    static readonly Rect Wide = new(-600, -700, MapW + 1200, MapH + 1400);
    static readonly Rect RoomBox = new(OX, OY, Tile * N, Tile * N);
    static readonly Rect Inner = new(OX + Tile, OY + Tile, Tile * (N - 2), Tile * (N - 2));
    // door gaps in the wall ring (tile rects) and the corridor floors behind them
    static readonly Rect GapW = Tr(0, 3, 1, 4), GapN = Tr(6, 0, 4, 1), GapS = Tr(2, 11, 4, 1), GapE = Tr(11, 4, 1, 4);
    static readonly Rect CorW = new(116, 272, 224, 224), CorN = new(620, -64, 224, 168), CorS = new(396, 720, 224, 224), CorE = new(900, 328, 224, 224);

    public override void Render(DrawingContext ctx)
    {
        using (ctx.PushTransform(GroundM()))
        {
            DrawPaper(ctx);
            foreach (var cor in new[] { CorW, CorN, CorS, CorE }) DrawCorridor(ctx, cor);
            DrawFloor(ctx);
            DrawMovement(ctx);
            Skia.Grain(ctx, new Rect(-300, -300, MapW + 600, MapH + 600));
            Skia.Shadow(ctx, Wide, RoomBox.Inflate(10), Shadow / 100, 14);
            DrawStanding(ctx);
            DrawArc(ctx);
            DrawExitLabels(ctx);
            DrawEnemyChips(ctx);
            DrawMoveTip(ctx);
        }
    }

    private void DrawPaper(DrawingContext ctx)
    {
        ctx.DrawRectangle(B(Ground), null, Wide);
        // the board's two soft radial lights: a cream one over the room, a warm stain lower right
        ctx.DrawRectangle(new RadialGradientBrush
        {
            Center = new RelativePoint(0.42, 0.52, RelativeUnit.Relative), RadiusX = RelativeScalar.Parse("22%"), RadiusY = RelativeScalar.Parse("20%"),
            GradientStops = { new GradientStop(Color.FromArgb(128, 255, 251, 238), 0), new GradientStop(Color.FromArgb(0, 255, 251, 238), 1) },
        }, null, new Rect(0, 0, MapW, MapH).Inflate(400));
        ctx.DrawRectangle(new RadialGradientBrush
        {
            Center = new RelativePoint(0.62, 0.7, RelativeUnit.Relative), RadiusX = RelativeScalar.Parse("30%"), RadiusY = RelativeScalar.Parse("25%"),
            GradientStops = { new GradientStop(Color.FromArgb(31, 150, 108, 48), 0), new GradientStop(Color.FromArgb(0, 150, 108, 48), 1) },
        }, null, new Rect(0, 0, MapW, MapH).Inflate(400));
    }

    private void Grid(DrawingContext ctx, Rect r)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            for (double x = r.Left; x <= r.Right + 0.1; x += Tile) { c.BeginFigure(new Point(x, r.Top), false); c.LineTo(new Point(x, r.Bottom)); c.EndFigure(false); }
            for (double y = r.Top; y <= r.Bottom + 0.1; y += Tile) { c.BeginFigure(new Point(r.Left, y), false); c.LineTo(new Point(r.Right, y)); c.EndFigure(false); }
        }
        ctx.DrawGeometry(null, P(Ink, 1, .12), g);
    }

    private void DrawCorridor(DrawingContext ctx, Rect cor)
    {
        ctx.DrawRectangle(B(Floor), null, cor);
        Grid(ctx, cor);
        // ink edges: the two long sides run through the wall thickness to the room floor, plus the far end
        var pen = P(Ink, 2.3);
        if (cor == CorW) { Ln(ctx, pen, 116, 272, 340, 272); Ln(ctx, pen, 116, 496, 340, 496); Ln(ctx, pen, 116, 272, 116, 496); }
        if (cor == CorE) { Ln(ctx, pen, 900, 328, 1124, 328); Ln(ctx, pen, 900, 552, 1124, 552); Ln(ctx, pen, 1124, 328, 1124, 552); }
        if (cor == CorN) { Ln(ctx, pen, 620, -64, 620, 160); Ln(ctx, pen, 844, -64, 844, 160); Ln(ctx, pen, 620, -64, 844, -64); }
        if (cor == CorS) { Ln(ctx, pen, 396, 720, 396, 944); Ln(ctx, pen, 620, 720, 620, 944); Ln(ctx, pen, 396, 944, 620, 944); }
        if (cor == CorN || cor == CorS)   // lintel strip across the far end
            ctx.DrawRectangle(B(Lintel), P(Ink, 1), cor == CorN ? new Rect(cor.Left, cor.Top - 7.8, cor.Width, 7.8) : new Rect(cor.Left, cor.Bottom, cor.Width, 7.8));
        // fade: opaque paper at the far end, clear at the room end
        var (a, b) = cor == CorW ? (new RelativePoint(0, .5, RelativeUnit.Relative), new RelativePoint(.75, .5, RelativeUnit.Relative))
                   : cor == CorE ? (new RelativePoint(1, .5, RelativeUnit.Relative), new RelativePoint(.25, .5, RelativeUnit.Relative))
                   : cor == CorN ? (new RelativePoint(.5, 0, RelativeUnit.Relative), new RelativePoint(.5, .7, RelativeUnit.Relative))
                   : (new RelativePoint(.5, 1, RelativeUnit.Relative), new RelativePoint(.5, .3, RelativeUnit.Relative));
        ctx.DrawRectangle(new LinearGradientBrush
        {
            StartPoint = a, EndPoint = b,
            GradientStops = { new GradientStop(Color.FromArgb(235, Ground.R, Ground.G, Ground.B), 0), new GradientStop(Color.FromArgb(0, Ground.R, Ground.G, Ground.B), 1) },
        }, null, cor.Inflate(1));
    }

    static void Ln(DrawingContext ctx, Pen pen, double x1, double y1, double x2, double y2) => ctx.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));

    private void DrawFloor(DrawingContext ctx)
    {
        ctx.DrawRectangle(B(Floor), null, Inner);
        foreach (var g in new[] { GapW, GapN, GapS, GapE }) { ctx.DrawRectangle(B(Floor), null, g); Grid(ctx, g); }
        Grid(ctx, Inner);
    }

    private static bool IsWall(int c, int r)
    {
        if (Pillars.Contains((c, r))) return true;
        if (c is < 0 or >= N || r is < 0 or >= N) return false;
        bool ring = c is 0 or N - 1 || r is 0 or N - 1;
        var mid = Tr(c, r).Center;
        return ring && !(GapW.Contains(mid) || GapN.Contains(mid) || GapS.Contains(mid) || GapE.Contains(mid));
    }

    /// <summary>Walls, pillars and tokens in one pass, north to south, so something further south hides what is behind it.</summary>
    private void DrawStanding(DrawingContext ctx)
    {
        var hatch = Hatch(WallBase, 6.2, 1.65, 1);
        var items = new List<(int row, int kind, Action draw)>();
        for (int c = 0; c < N; c++) for (int r = 0; r < N; r++) if (IsWall(c, r)) { int cc = c, rr = r; items.Add((r, 0, () => DrawBlock(ctx, cc, rr, hatch))); }
        foreach (var u in Units) { var uu = u; items.Add((u.R, 1, () => DrawUnit(ctx, uu))); }
        foreach (var it in items.OrderBy(i => i.row).ThenBy(i => i.kind)) it.draw();
    }

    private void DrawBlock(DrawingContext ctx, int c, int r, IBrush hatch)
    {
        var rect = Tr(c, r);
        double s = WallHeight * Sin, L = s / Cos;
        bool south = !IsWall(c, r + 1);
        if (south && s > 0)   // what the wall casts on the floor in front of it
            ctx.DrawRectangle(new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(70, 0x24, 0x17, 0x0c), 0), new GradientStop(Color.FromArgb(0, 0x24, 0x17, 0x0c), 1) } }, null, new Rect(rect.X, rect.Bottom, Tile, 14 + L));
        using var lift = ctx.PushTransform(Lift(s));
        if (south && s > 0)   // the face you see: darker than the top, ink lines at the foot and the corners
        {
            var face = new Rect(rect.X, rect.Bottom, Tile, L);
            ctx.DrawRectangle(new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#b39f72"), 0), new GradientStop(Color.Parse("#7d6a46"), 1) } }, null, face);
            ctx.DrawLine(P(Ink, 2), face.BottomLeft, face.BottomRight);
            if (!IsWall(c - 1, r)) ctx.DrawLine(P(Ink, 1.6), face.TopLeft, face.BottomLeft);
            if (!IsWall(c + 1, r)) ctx.DrawLine(P(Ink, 1.6), face.TopRight, face.BottomRight);
        }
        using (ctx.PushGeometryClip(new RectangleGeometry(rect))) ctx.DrawRectangle(hatch, null, RoomBox);   // top: the same 45 degree hatch, running on across tiles
        var rim = P(Ink, 2.1);
        if (!IsWall(c, r - 1)) ctx.DrawLine(rim, rect.TopLeft, rect.TopRight);
        if (!IsWall(c, r + 1)) ctx.DrawLine(rim, rect.BottomLeft, rect.BottomRight);
        if (!IsWall(c - 1, r)) ctx.DrawLine(rim, rect.TopLeft, rect.BottomLeft);
        if (!IsWall(c + 1, r)) ctx.DrawLine(rim, rect.TopRight, rect.BottomRight);
    }

    private static IBrush Hatch(Color bg, double step, double line, double _)
    {
        var d = new DrawingGroup();
        d.Children.Add(new GeometryDrawing { Brush = B(bg), Geometry = new RectangleGeometry(new Rect(0, 0, step, step)) });
        d.Children.Add(new GeometryDrawing { Pen = P(Ink, line), Geometry = new LineGeometry(new Point(0, -1), new Point(0, step + 1)) });
        return new DrawingBrush(d)
        {
            TileMode = TileMode.Tile, Stretch = Stretch.None,
            DestinationRect = new RelativeRect(0, 0, step, step, RelativeUnit.Absolute),
            SourceRect = new RelativeRect(0, 0, step, step, RelativeUnit.Absolute),
            Transform = new RotateTransform(45),
        };
    }

    private void DrawMovement(DrawingContext ctx)
    {
        // everything Isolde can reach this turn, faintly blue
        for (int c = 1; c < N - 1; c++) for (int r = 1; r < N - 1; r++)
            if (_dist[c, r] is > 0 and <= MoveBudget) ctx.DrawRectangle(B(Blue, .07), null, Tr(c, r));
        if (_hover is { } h && !PowerMode) ctx.DrawRectangle(null, P(Gilt, 2.4), Tr(h.c, h.r).Deflate(2));

        List<(int c, int r)> path;
        if (PowerMode)
        {
            path = _plan?.Path ?? [];
            if (_plan is { } pl)
            {
                ctx.DrawRectangle(null, P(Red, 2.4), Tr(pl.Foe.C, pl.Foe.R).Deflate(2));
                if (pl.Ok)
                {
                    // the reach of the power from where Isolde will stand, and where that is
                    var fc = TileCentre(pl.From.c, pl.From.r);
                    ctx.DrawEllipse(B(Red, .05), P(Red, 1.6, .65, new DashStyle([6, 5], 0)), fc, Range * Tile, Range * Tile);
                    if (pl.Path.Count > 0)
                        ctx.DrawRectangle(B(Blue, .12), P(Blue, 1.8, 1, new DashStyle([4, 3], 0)), new Rect(fc.X - 22, fc.Y - 22, 44, 44), 8, 8);
                }
            }
        }
        else path = PathTo(_hover ?? _target);
        if (path.Count == 0) return;

        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(TileCentre(_mover.C, _mover.R), false);
            foreach (var (c, r) in path) g.LineTo(TileCentre(c, r));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(B(Blue, .8), 2.2, new DashStyle([5, 4], 0)) { LineCap = PenLineCap.Round }, line);
        int i = 1;
        foreach (var (c, r) in path)
        {
            var p = TileCentre(c, r);
            ctx.DrawEllipse(B(Paper), P(Blue, 1.5), p, 11, 11);
            Text(ctx, i++.ToString(), 11, FontWeight.Bold, Blue, p, center: true);
        }
    }

    /// <summary>The ranged attack: a parabola from the firing tile to the target. Its height is drawn as the board draws all height (lifted on screen by h * sin tilt),
    /// with the same path on the floor as a thin dashed ground track, so the eye can read where it lands.</summary>
    private void DrawArc(DrawingContext ctx)
    {
        if (_plan is not { Ok: true } p) return;
        var a = TileCentre(p.From.c, p.From.r); var b = TileCentre(p.Foe.C, p.Foe.R);
        double tok = WallHeight / 2 * Sin;                                 // arc leaves and lands at token-top height
        double peak = Math.Clamp(new Vector(b.X - a.X, b.Y - a.Y).Length * 0.3, 26, 96) * Math.Max(Sin, .25);
        const int Seg = 40;
        Point OnFloor(double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        Point Air(double t) { var g = OnFloor(t); return new Point(g.X, g.Y - (tok + 4 * peak * t * (1 - t)) / Cos); }

        var track = new StreamGeometry(); var arc = new StreamGeometry();
        using (var gt = track.Open()) using (var ga = arc.Open())
        {
            gt.BeginFigure(OnFloor(0), false); ga.BeginFigure(Air(0), false);
            for (int i = 1; i <= Seg; i++) { gt.LineTo(OnFloor((double)i / Seg)); ga.LineTo(Air((double)i / Seg)); }
            gt.EndFigure(false); ga.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(B(Ink, .3), 1.4, new DashStyle([2, 4], 0)), track);
        ctx.DrawGeometry(null, new Pen(B(Paper, .75), 6.5) { LineCap = PenLineCap.Round }, arc);       // paper halo so it reads over hatch and floor
        ctx.DrawGeometry(null, new Pen(B(Red), 3) { LineCap = PenLineCap.Round }, arc);

        // arrowhead along the last stretch
        var tip = Air(1); var back = Air(1 - 1.0 / Seg * 2);
        var dir = new Vector(tip.X - back.X, tip.Y - back.Y); dir /= dir.Length;
        var nrm = new Vector(-dir.Y, dir.X);
        var head = new StreamGeometry();
        using (var gh = head.Open())
        {
            gh.BeginFigure(tip + dir * 3, true);
            gh.LineTo(tip - dir * 12 + nrm * 7); gh.LineTo(tip - dir * 12 - nrm * 7);
            gh.EndFigure(true);
        }
        ctx.DrawGeometry(B(Red), P(Ink, 1), head);
        ctx.DrawEllipse(null, P(Red, 2.2), new Point(b.X, b.Y - tok / Cos), 26, 26);                       // where it lands

        // hit chance at the top of the arc, as on the A2 board
        var apex = Air(.5);
        var f = Format($"{HitChance(p)}%", 13, FontWeight.Bold, Red, title: true);
        var chip = new Rect(apex.X - f.Width / 2 - 8, apex.Y - 34 / Cos, f.Width + 16, 20);
        using (ctx.PushTransform(Upright(apex)))
        {
            ctx.DrawRectangle(B(Paper), P(Red, 1), chip, 0, 0, BoxShadows.Parse("0 2 5 0 #44231508"));
            ctx.DrawText(f, new Point(chip.X + 8, chip.Y + (20 - f.Height) / 2));
        }
    }

    private static int HitChance(Plan p) => Math.Clamp(92 - (int)(Dist(p.From, (p.Foe.C, p.Foe.R)) * 7), 10, 95);

    // ───────── tokens ─────────

    private static Color Darken(Color c, double f) => Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));

    /// <summary>A token is a slab: its footprint stacked one screen pixel at a time up to the token height, then the face on top with its letter or glyph kept upright.</summary>
    private void DrawUnit(DrawingContext ctx, Unit u)
    {
        var p = TileCentre(u.C, u.R);
        const double S = 44;
        var box = new Rect(p.X - S / 2, p.Y - S / 2, S, S);
        bool enemy = u.Side == Side.Enemy;
        double rad = enemy ? S / 2 : 8;
        var side = enemy ? Darken(Red, .55) : u.Active ? Darken(Blue, .55) : Color.Parse("#b9a67a");
        double h = WallHeight / 2 * Sin;                       // token height on screen
        int steps = (int)Math.Round(h);
        for (int i = 0; i <= steps; i++)
            using (ctx.PushTransform(Lift(i)))
                ctx.DrawRectangle(B(side), P(Ink, 1.2), box, rad, rad, i == 0 ? BoxShadows.Parse("0 4 8 0 #66231508") : default);

        using var top = ctx.PushTransform(Lift(h));
        if (enemy)
        {
            ctx.DrawRectangle(B(Red), P(Ink, 1.5), box, rad, rad);
            using (ctx.PushTransform(Upright(p)))
            using (ctx.PushTransform(Matrix.CreateScale(.95, .95) * Matrix.CreateTranslation(p.X - 11.4, p.Y - 11.4)))
                ctx.DrawGeometry(B(Color.Parse("#f3e6c4")), null, Geometry.Parse("M12 2 C12 2 5 9 5 14 a7 7 0 0 0 14 0 C19 9 12 2 12 2 Z M12 12 c0 2.5 -2 3.5 -2 5.5 a2 2 0 0 0 4 0 c0 -2 -2 -3 -2 -5.5 Z"));
            return;
        }
        if (u.Active)
        {
            ctx.DrawRectangle(B(Blue), P(Ink, 1.2), box, rad, rad);
            ctx.DrawRectangle(null, P(Paper, 1.4), box.Deflate(4), 5, 5);
        }
        else
        {
            ctx.DrawRectangle(B(Paper), P(u.Edge, 1.5), box, rad, rad);
            ctx.DrawRectangle(null, P(Ink, 1, .18), box.Deflate(4), 5, 5);
        }
        using (ctx.PushTransform(Upright(p)))
            Text(ctx, u.Letter, 21, FontWeight.Bold, u.Active ? Color.Parse("#f7ecd2") : InkSoft, p, title: true, center: true);
    }

    private void DrawEnemyChips(DrawingContext ctx)
    {
        foreach (var u in Units.Where(x => x.Side == Side.Enemy))
        {
            var p = TileCentre(u.C, u.R);
            var name = Format(u.Name, 13, FontWeight.Bold, Red, title: true);
            var hp = u.Hp is null ? null : Format(u.Hp, 12, FontWeight.Bold, InkSoft);
            double w = name.Width + (hp is null ? 0 : hp.Width + 6) + 16;
            var box = new Rect(p.X - w / 2, p.Y - 22 - 22 - 6, w, 22);
            ctx.DrawRectangle(B(Paper), P(Red, 1), box, 0, 0, BoxShadows.Parse("0 2 5 0 #44231508"));
            ctx.DrawText(name, new Point(box.X + 8, box.Y + (22 - name.Height) / 2));
            if (hp is not null) ctx.DrawText(hp, new Point(box.X + 8 + name.Width + 6, box.Y + (22 - hp.Height) / 2));
        }
    }

    private void Tip(DrawingContext ctx, Point at, FormattedText l1, FormattedText? l1b, FormattedText l2)
    {
        double w = Math.Max(l1.Width + (l1b?.Width ?? 0), l2.Width) + 20;
        var box = new Rect(at.X, at.Y, w, 46);
        ctx.DrawRectangle(B(Paper), P(Ink, 1, .6), box, 2, 2, BoxShadows.Parse("0 4 10 0 #55231508"));
        ctx.DrawText(l1, new Point(box.X + 10, box.Y + 6));
        if (l1b is not null) ctx.DrawText(l1b, new Point(box.X + 10 + l1.Width, box.Y + 6));
        ctx.DrawText(l2, new Point(box.X + 10, box.Y + 25));
    }

    private void DrawMoveTip(DrawingContext ctx)
    {
        if (PowerMode)
        {
            if (_plan is not { } p)
            {
                Tip(ctx, new Point(RoomBox.Center.X - 110, OY + Tile + 10), Format(PowerName, 14, FontWeight.Bold, Red), Format($" · range {Range}", 14, FontWeight.Normal, Ink),
                    Format("point at a target · right-click cancels", 12, FontWeight.Normal, InkSoft, italic: true));
                return;
            }
            if (!p.Ok)
            {
                var fc = TileCentre(p.Foe.C, p.Foe.R);
                Tip(ctx, new Point(fc.X + 28, fc.Y - 22), Format("Out of reach", 14, FontWeight.Bold, Red), null,
                    Format($"no tile within {MoveBudget} moves has a clear shot", 12, FontWeight.Normal, InkSoft, italic: true));
                return;
            }
            var from = TileCentre(p.From.c, p.From.r);
            Tip(ctx, new Point(from.X - 14, from.Y + 26), Format($"{PowerName} · {HitChance(p)}%", 14, FontWeight.Bold, Red), null,
                Format(p.Path.Count == 0 ? "in range, no move needed" : $"Move {p.Path.Count} of {MoveBudget}, then fire · range {Range}", 12, FontWeight.Normal, InkSoft, italic: true));
            return;
        }
        var path = PathTo(_hover ?? _target);
        if (path.Count == 0) return;
        var end = TileCentre(path[^1].c, path[^1].r);
        Tip(ctx, new Point(end.X - 14, end.Y + 26), Format($"Move {path.Count}", 14, FontWeight.Bold, Blue), Format($" of {MoveBudget}", 14, FontWeight.Normal, Ink),
            Format("click to go · right-click cancels", 12, FontWeight.Normal, InkSoft, italic: true));
    }

    private void DrawExitLabels(DrawingContext ctx)
    {
        void Exit(string title, string sub, double x, double y, double w, TextAlignment al)
        {
            foreach (var (txt, size, fw, italic, dy) in new[] { (title, 15.0, FontWeight.Bold, false, 0.0), (sub, 13.0, FontWeight.Normal, true, 18.0) })
            {
                var shade = Format(txt, size, fw, Colors.Black, title: !italic, italic: italic); shade.MaxTextWidth = w; shade.TextAlignment = al;
                var f = Format(txt, size, fw, Label, title: !italic, italic: italic); f.MaxTextWidth = w; f.TextAlignment = al;
                using (ctx.PushOpacity(.6)) ctx.DrawText(shade, new Point(x + .5, y + dy + 1.5));
                ctx.DrawText(f, new Point(x, y + dy));
            }
        }
        Exit("Hall", "the way you came", -76, 362, 220, TextAlignment.Right);
        Exit("Guard post", "cleared", 622, -42, 220, TextAlignment.Center);
        Exit("Unexplored", "south door", 398, 854, 220, TextAlignment.Center);
        Exit("Unexplored", "east door", 1095, 406, 220, TextAlignment.Left);
    }

    // ───────── text ─────────

    static FontFamily Family(bool title) => (FontFamily)Application.Current!.FindResource(title ? "BzTitleFont" : "BzBodyFont")!;

    static FormattedText Format(string s, double size, FontWeight w, Color col, bool title = false, bool italic = false) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Family(title), italic ? FontStyle.Italic : FontStyle.Normal, w), size, B(col));

    static void Text(DrawingContext ctx, string s, double size, FontWeight w, Color col, Point at, bool title = false, bool center = false)
    {
        var f = Format(s, size, w, col, title);
        ctx.DrawText(f, center ? new Point(at.X - f.Width / 2, at.Y - f.Height / 2) : at);
    }
}
