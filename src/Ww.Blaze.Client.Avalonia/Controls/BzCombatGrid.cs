using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The combat grid (CombatGrid, CombatGridMove, CombatGridAura boards), custom drawn from a <see cref="CombatGridState"/>.
/// The board draws 48 px squares; the tile size here is a property (32 px for a 16 × 16 room with its wall ring in 576 px,
/// decisions D6 and D17) and tokens, bars, badges and chips scale with it, with floors so they stay readable (problem P6).
/// The look is the earlier component the Illuminated Combat screen shows today (decision D4); its conversion is M5.6.
/// </summary>
public class BzCombatGrid : Control
{
    public static readonly StyledProperty<CombatGridState?> StateProperty = AvaloniaProperty.Register<BzCombatGrid, CombatGridState?>(nameof(State));
    public static readonly StyledProperty<double> TileSizeProperty = AvaloniaProperty.Register<BzCombatGrid, double>(nameof(TileSize), 32);

    public static readonly StyledProperty<double> TiltProperty = AvaloniaProperty.Register<BzCombatGrid, double>(nameof(Tilt), ViewSettings.DefaultTilt);

    static BzCombatGrid()
    {
        AffectsRender<BzCombatGrid>(StateProperty, TileSizeProperty, TiltProperty);
        AffectsMeasure<BzCombatGrid>(StateProperty, TileSizeProperty, TiltProperty);
        StateProperty.Changed.AddClassHandler<BzCombatGrid>((g, _) => g.UpdateHoverFade());
    }

    public CombatGridState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }

    /// <summary>Camera lean in degrees (0 to 40): the room is squashed vertically by cos(tilt) and things that stand on it (walls, pillars, tokens) are lifted by their height times sin(tilt),
    /// like a tabletop seen from the front (the Parchment Room proof of concept). Starts at the player's option.</summary>
    public double Tilt { get => GetValue(TiltProperty); set => SetValue(TiltProperty, Math.Clamp(value, 0, ViewSettings.MaxTilt)); }

    public BzCombatGrid() => Tilt = ViewSettings.Tilt;

    // -- oblique projection -------------------------------------------------------------------------------------------------
    // Ground points squash about the middle of the control; something h px tall is lifted on screen by h * sin(tilt), which inside the ground transform is a translation of -lift / cos.
    // Text and glyphs on standing things are counter-scaled (Upright) so they stay round.

    private double Cos => Math.Cos(Tilt * Math.PI / 180);
    private double Sin => Math.Sin(Tilt * Math.PI / 180);
    /// <summary>Room left above the squashed floor for the tops of the walls (screen px).</summary>
    private double Headroom => WallHeight * Sin;
    private Matrix GroundM() => Matrix.CreateScale(1, Cos) * Matrix.CreateTranslation(0, Headroom);
    private Matrix Lift(double screenPx) => Matrix.CreateTranslation(0, -screenPx / Cos);
    private Matrix Upright(Point p) => Matrix.CreateTranslation(-p.X, -p.Y) * Matrix.CreateScale(1, 1 / Cos) * Matrix.CreateTranslation(p.X, p.Y);
    /// <summary>Wall and pillar height in px on the flat board; a token is half of it. A little under a third of a tile.</summary>
    private double WallHeight => TileSize * 0.45;

    /// <summary>The square under the pointer as (column, row) of the drawn grid, or null off the grid.</summary>
    public (int Col, int Row)? SquareAt(Point p)
    {
        if (State is not { } s) return null;
        p = new Point(p.X, (p.Y - Headroom) / Cos);   // back from the screen to the ground
        if (p.X < 0 || p.Y < 0) return null;
        int c = (int)(p.X / TileSize), r = (int)(p.Y / TileSize);
        return c < s.Columns && r < s.Rows ? (c, r) : null;
    }

    /// <summary>Where a square's floor is on this control (for anchoring cards and tips).</summary>
    public Rect SquareRect(int col, int row)
    {
        var top = new Point(col * TileSize, Headroom + row * TileSize * Cos);
        return new Rect(top, new Size(TileSize, TileSize * Cos));
    }

    /// <summary>Raised with the square (drawn grid coordinates) the left button went down on.</summary>
    public event Action<int, int>? SquarePressed;

    /// <summary>Raised when the pointer moves to another square, or off the grid (null).</summary>
    public event Action<(int Col, int Row)?>? SquareHovered;

    private (int, int)? _hovered;

    private const double HoverFadeSeconds = 0.5;
    private readonly Dictionary<(int Col, int Row), double> _hoverFade = [];
    private DispatcherTimer? _hoverTimer;
    private readonly Stopwatch _hoverClock = new();
    private TimeSpan _hoverLastTick;

    /// <summary>Current hover fade intensity in [0, 1] for a grid square.</summary>
    public double HoverFade(int col, int row) => _hoverFade.TryGetValue((col, row), out var v) ? v : 0.0;

    private static bool IsHoverableSquare(CombatGridState s, int c, int r) =>
        s.IsPlayable(c, r) && s.Terrain[c, r] is Terrain.Floor or Terrain.Rubble;

    private bool IsHoveredSquare(CombatGridState s, int c, int r) =>
        _hovered == (c, r) && IsHoverableSquare(s, c, r);

    private void UpdateHoverFade()
    {
        if (State is { } s && _hovered is var (hc, hr) && IsHoveredSquare(s, hc, hr))
            _hoverFade.TryAdd((hc, hr), 0.0);

        bool needsAnimation = false;
        foreach (var (cell, val) in _hoverFade)
        {
            double target = State is { } st && IsHoveredSquare(st, cell.Col, cell.Row) ? 1.0 : 0.0;
            if (Math.Abs(val - target) > 1e-6) { needsAnimation = true; break; }
        }

        if (!needsAnimation) return;
        _hoverTimer ??= CreateHoverTimer();
        if (!_hoverTimer.IsEnabled)
        {
            _hoverClock.Restart();
            _hoverLastTick = TimeSpan.Zero;
            _hoverTimer.Start();
        }
    }

    private DispatcherTimer CreateHoverTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        t.Tick += (_, _) =>
        {
            var now = _hoverClock.Elapsed;
            var dt = Math.Clamp((now - _hoverLastTick).TotalSeconds, 0, 0.1);
            _hoverLastTick = now;
            AdvanceHoverFade(dt);
        };
        return t;
    }

    /// <summary>Advances the move-grid hover fade animation by <paramref name="seconds"/>. Returns true while any cell is still fading.</summary>
    public bool AdvanceHoverFade(double seconds)
    {
        if (seconds <= 0 || _hoverFade.Count == 0) return false;
        double step = seconds / HoverFadeSeconds;
        bool changed = false;
        bool anyMoving = false;
        List<(int Col, int Row)>? remove = null;

        foreach (var cell in _hoverFade.Keys.ToArray())
        {
            double val = _hoverFade[cell];
            double target = State is { } s && IsHoveredSquare(s, cell.Col, cell.Row) ? 1.0 : 0.0;
            double next = val < target ? Math.Min(1.0, val + step) : Math.Max(0.0, val - step);
            if (Math.Abs(next - val) > 1e-9) changed = true;
            if (next <= 0.0 && target == 0.0) (remove ??= []).Add(cell);
            else
            {
                _hoverFade[cell] = next;
                if (Math.Abs(next - target) > 1e-6) anyMoving = true;
            }
        }

        if (remove is not null)
            foreach (var cell in remove) _hoverFade.Remove(cell);

        if (changed) InvalidateVisual();
        if (!anyMoving)
        {
            _hoverTimer?.Stop();
            _hoverClock.Stop();
        }
        return anyMoving;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _hoverTimer?.Stop();
        _hoverClock.Stop();
    }

    protected override void OnPointerPressed(global::Avalonia.Input.PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && SquareAt(e.GetPosition(this)) is { } sq) SquarePressed?.Invoke(sq.Col, sq.Row);
    }

    protected override void OnPointerMoved(global::Avalonia.Input.PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var sq = SquareAt(e.GetPosition(this));
        if (sq == _hovered) return;
        _hovered = sq;
        UpdateHoverFade();
        SquareHovered?.Invoke(sq);
    }

    protected override void OnPointerExited(global::Avalonia.Input.PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hovered is null) return;
        _hovered = null;
        UpdateHoverFade();
        SquareHovered?.Invoke(null);
    }
    public double TileSize { get => GetValue(TileSizeProperty); set => SetValue(TileSizeProperty, value); }

    protected override Size MeasureOverride(Size available) =>
        State is { } s ? new Size(s.Columns * TileSize, s.Rows * TileSize * Cos + Headroom) : default;

    // -- colours of the board ----------------------------------------------------------------------------------------

    // Parchment kit: the room is vellum, walls are hatched in ink, overlays are pigments.
    private static readonly Color FloorBg = Palette.FloorPaper;
    private static readonly Color FloorLine = Palette.Alpha(Palette.Ink, 36);
    private static readonly Color WallBg = Palette.WallTop;
    private static readonly Color RubbleBg = Palette.Alpha(Palette.RubbleWash, 26);
    private static readonly Color DoorBg = Palette.Rubble;
    private static readonly Color Gilt = Palette.Gilt;
    private static readonly Color Red = Palette.Rubric;
    private static readonly Color Ember = Palette.Rubric;
    private static readonly Color Lapis = Palette.Lapis;
    private static readonly Color Verdigris = Palette.Verdigris;
    private static readonly Color Text = Palette.Ink;
    private static readonly Color Dark = Palette.PaperLight;
    private static readonly Color Paper = Palette.Paper;

    private static readonly Geometry Skull = Geometry.Parse("M12 4 C8 4 5 7 5 10.5 C5 13 6.5 14 7.5 14.8 V18 H16.5 V14.8 C17.5 14 19 13 19 10.5 C19 7 16 4 12 4 Z M9.5 10.5 a1.4 1.4 0 1 0 0.01 0 M14.5 10.5 a1.4 1.4 0 1 0 0.01 0 M10.5 18 V16 M13.5 18 V16");
    private static readonly Geometry ShieldIcon = Geometry.Parse("M12 3 L19 6 V12 C19 16.5 15.8 19.5 12 21 C8.2 19.5 5 16.5 5 12 V6 Z");
    private static readonly Geometry WandIcon = Geometry.Parse("M4 20 L14 10 M17 3 L18 6 L21 7 L18 8 L17 11 L16 8 L13 7 L16 6 Z");
    private static readonly Geometry SwordIcon = Geometry.Parse("M19 5 L8 16 M16 5 H19 V8 M6 14 L10 18 M5 19 L7 17");
    private static readonly Geometry BowIcon = Geometry.Parse("M7 5 C14 7 14 17 7 19 M7 5 L7 19 M4 12 H19 M16 9 L19 12 L16 15");

    private static readonly (string Points, string Fill)[] RubblePolys =
    [
        ("5,24 12,18 19,22 16,30 8,31", Palette.Hex.RubbleShade),
        ("19,11 27,8 31,16 24,20", Palette.Hex.RubbleDark),
        ("22,25 30,23 33,31 25,33", Palette.Hex.RubbleMid),
        ("5,7 12,5 14,12 7,14", Palette.Hex.RubbleDark),
    ];

    private FormattedText Format(string text, double size, Color colour, bool bold)
    {
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size, new SolidColorBrush(colour));
    }

    private void DrawCentered(DrawingContext ctx, string text, double size, Color colour, Rect box)
    {
        var f = Format(text, size, colour, true);
        ctx.DrawText(f, new Point(box.X + (box.Width - f.Width) / 2, box.Y + (box.Height - f.Height) / 2));
    }

    public override void Render(DrawingContext ctx)
    {
        if (State is not { } s) return;
        var T = TileSize;
        var k = T / 48.0;
        if (!ReferenceEquals(_looksFor, s)) { _looks = TileLooks.Roll(s); _looksFor = s; }
        _exitTiles = ExitBlocks(s).Select(e => e.Tile).ToHashSet();
        using var ground = ctx.PushTransform(GroundM());
        ctx.DrawRectangle(new SolidColorBrush(FloorBg), null, new Rect(0, 0, s.Columns * T, s.Rows * T));

        // Floor grid lines.
        var linePen = new Pen(new SolidColorBrush(FloorLine), 1);
        for (var c = 0; c <= s.Columns; c++) ctx.DrawLine(linePen, new Point(c * T + 0.5, 0), new Point(c * T + 0.5, s.Rows * T));
        for (var r = 0; r <= s.Rows; r++) ctx.DrawLine(linePen, new Point(0, r * T + 0.5), new Point(s.Columns * T, r * T + 0.5));

        // the corridor floor one tile outside each exit, between the walls that carry on
        var floorFill = new SolidColorBrush(FloorBg);
        foreach (var (c, r) in ExitFloors(s))
        {
            ctx.DrawRectangle(floorFill, null, new Rect(c * T, r * T, T, T));
            ctx.DrawLine(linePen, new Point(c * T + 0.5, r * T), new Point(c * T + 0.5, (r + 1) * T));
            ctx.DrawLine(linePen, new Point(c * T, r * T + 0.5), new Point((c + 1) * T, r * T + 0.5));
            ctx.DrawLine(linePen, new Point((c + 1) * T + 0.5, r * T), new Point((c + 1) * T + 0.5, (r + 1) * T));
            ctx.DrawLine(linePen, new Point(c * T, (r + 1) * T + 0.5), new Point((c + 1) * T, (r + 1) * T + 0.5));
            TileLooks.Draw(ctx, s, TileLooks.RollOutside(s, c, r), false, c, r, new Point(c * T, r * T), T, ContentBox(c, r, T));
        }

        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
                DrawCell(ctx, s, c, r, T, k);

        // the outline of the field, left open across the exits
        var outline = new Pen(new SolidColorBrush(Text), 1.5);
        double W = s.Columns * T, H = s.Rows * T;
        void Edge(bool horizontal, double at, int count, Func<int, bool> door, double length)
        {
            for (int i = 0, start = -1; i <= count; i++)
            {
                bool open = i == count || door(i);
                if (!open && start < 0) start = i;
                if (open && start >= 0)
                {
                    var a = start * T - (start == 0 ? 0.75 : 0); var b = i * T + (i == count ? 0.75 : 0);
                    if (horizontal) ctx.DrawLine(outline, new Point(a, at), new Point(b, at)); else ctx.DrawLine(outline, new Point(at, a), new Point(at, b));
                    start = -1;
                }
            }
        }
        Edge(true, 0.75, s.Columns, c => s.Terrain[c, 0] == Terrain.Door, W);
        Edge(true, H - 0.75, s.Columns, c => s.Terrain[c, s.Rows - 1] == Terrain.Door, W);
        Edge(false, 0.75, s.Rows, r => s.Terrain[0, r] == Terrain.Door, H);
        Edge(false, W - 0.75, s.Rows, r => s.Terrain[s.Columns - 1, r] == Terrain.Door, H);

        DrawDoors(ctx, s, T, k);
        // flat things on the floor first, then everything that stands north to south, then labels over the lot
        DrawMoveContour(ctx, s.AllyMoveContour, Palette.Alpha(Palette.Lapis, 145), Math.Max(1.3, 1.6 * k), T);
        DrawMoveContour(ctx, s.EnemyMoveContour, Palette.Rubric, Math.Max(2.0, 2.5 * k), T);
        if (s.Attack is { } a) DrawAttackFloor(ctx, a, T, k);
        if (s.Aim is { } aim) DrawAim(ctx, aim, T, k);
        if (s.Path is { } p) DrawPath(ctx, p, T, k);
        DrawStanding(ctx, s, T, k);
        if (s.Attack is { } a2) DrawAttackLabels(ctx, a2, T, k);
        if (s.Path is { } p2 && p2.Steps.Count > 0)
        {
            var (dc, dr) = p2.Steps[^1];
            DrawChip(ctx, p2.Chip, new Point((dc + 1) * T + 4 * k, dr * T - 26 * k), Text, Dark, 0, k);
        }
    }

    // -- standing things: walls, pillars and tokens in one pass, north to south, so what is further south hides what is behind it -----

    private TileLooks.Look[,]? _looks;
    private CombatGridState? _looksFor;
    private HashSet<(int, int)> _exitTiles = [];
    /// <summary>A wall, or one of the decorative wall tiles outside an exit (so a wall and its continuation join without a seam).</summary>
    private bool Wall(CombatGridState s, int c, int r) => IsWall(s, c, r) || _exitTiles.Contains((c, r));

    private static bool IsWall(CombatGridState s, int c, int r) => c >= 0 && r >= 0 && c < s.Columns && r < s.Rows && s.Terrain[c, r] is Terrain.Wall or Terrain.Pillar;

    private void DrawStanding(DrawingContext ctx, CombatGridState s, double T, double k)
    {
        var items = new List<(int Row, int Kind, Action Draw)>();
        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
                if (IsWall(s, c, r)) { int cc = c, rr = r; items.Add((r, 0, () => DrawBlock(ctx, s, cc, rr, T, k))); }
        foreach (var (tile, inward) in ExitBlocks(s)) { var (tc, tr, dir) = (tile.c, tile.r, inward); items.Add((tr, 0, () => DrawSlab(ctx, new Rect(tc * T, tr * T, T, T), dir))); }
        foreach (var u in s.Units) { var uu = u; items.Add((u.Row, 1, () => DrawUnit(ctx, uu, T, k))); }
        foreach (var it in items.OrderBy(i => i.Row).ThenBy(i => i.Kind)) it.Draw();
    }

    /// <summary>The decorative wall tiles outside each exit (a door in the outer ring): the walls on both sides of the doorway carry on one tile outward, leaving the doorway itself open.
    /// Each is the tile (possibly outside the grid) and the direction toward the room, (dc, dr). Not part of the playable grid.</summary>
    private static IEnumerable<((int c, int r) Tile, (int Dc, int Dr) Inward)> ExitBlocks(CombatGridState s)
    {
        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
            {
                if (s.Terrain[c, r] != Terrain.Door) continue;
                bool Door(int cc, int rr) => cc >= 0 && rr >= 0 && cc < s.Columns && rr < s.Rows && s.Terrain[cc, rr] == Terrain.Door;
                if (r == 0 || r == s.Rows - 1)
                {
                    int tr = r == 0 ? -1 : s.Rows; var dir = (0, r == 0 ? 1 : -1);
                    if (!Door(c - 1, r)) yield return ((c - 1, tr), dir);
                    if (!Door(c + 1, r)) yield return ((c + 1, tr), dir);
                }
                else if (c == 0 || c == s.Columns - 1)
                {
                    int tc = c == 0 ? -1 : s.Columns; var dir = (c == 0 ? 1 : -1, 0);
                    if (!Door(c, r - 1)) yield return ((tc, r - 1), dir);
                    if (!Door(c, r + 1)) yield return ((tc, r + 1), dir);
                }
            }
    }

    /// <summary>The floor tile outside each exit door (outside the grid): the corridor floor between the two wall tiles.</summary>
    private static IEnumerable<(int C, int R)> ExitFloors(CombatGridState s)
    {
        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
            {
                if (s.Terrain[c, r] != Terrain.Door) continue;
                if (r == 0) yield return (c, -1);
                else if (r == s.Rows - 1) yield return (c, s.Rows);
                else if (c == 0) yield return (-1, r);
                else if (c == s.Columns - 1) yield return (s.Columns, r);
            }
    }

    /// <summary>The area each exit takes outside the field (its corridor floor and the two wall tiles beside it, lifted tops included), in the coordinates of this control, one rectangle per exit.</summary>
    public IReadOnlyList<Rect> ExitBounds()
    {
        var list = new List<Rect>();
        if (State is not { } s) return list;
        double T = TileSize, h = T * Cos, W = s.Columns * T;
        bool Door(int c, int r) => c >= 0 && r >= 0 && c < s.Columns && r < s.Rows && s.Terrain[c, r] == Terrain.Door;
        // runs of doors along each side: the run's tiles plus one wall tile at each end
        for (var c = 0; c < s.Columns; c++)
        {
            if (Door(c, 0) && !Door(c - 1, 0)) { int e = c; while (Door(e + 1, 0)) e++; list.Add(new Rect((c - 1) * T, -h, (e - c + 3) * T, h + Headroom)); }
            if (Door(c, s.Rows - 1) && !Door(c - 1, s.Rows - 1)) { int e = c; while (Door(e + 1, s.Rows - 1)) e++; list.Add(new Rect((c - 1) * T, Headroom + s.Rows * h - Headroom, (e - c + 3) * T, h + Headroom)); }
        }
        for (var r = 0; r < s.Rows; r++)
        {
            if (Door(0, r) && !Door(0, r - 1)) { int e = r; while (Door(0, e + 1)) e++; list.Add(new Rect(-T, Headroom + (r - 1) * h - Headroom, T, (e - r + 3) * h + Headroom)); }
            if (Door(s.Columns - 1, r) && !Door(s.Columns - 1, r - 1)) { int e = r; while (Door(s.Columns - 1, e + 1)) e++; list.Add(new Rect(W, Headroom + (r - 1) * h - Headroom, T, (e - r + 3) * h + Headroom)); }
        }
        return list;
    }

    /// <summary>A wall tile outside an exit, continuing the room's wall: hatched top lifted by the wall height, the face below it when the tile south of it is open, and a rim on every edge but the one joining the room's wall.</summary>
    private void DrawSlab(DrawingContext ctx, Rect tile, (int Dc, int Dr) inward)
    {
        double sh = WallHeight * Sin, L = sh / Cos;
        using var lift = ctx.PushTransform(Lift(sh));
        if (sh > 0 && inward != (0, 1))
        {
            var face = new Rect(tile.X, tile.Bottom, tile.Width, L);
            ctx.DrawRectangle(Face, null, face);
            ctx.DrawLine(new Pen(new SolidColorBrush(Text), 1.8), face.BottomLeft, face.BottomRight);
            if (inward != (-1, 0)) ctx.DrawLine(new Pen(new SolidColorBrush(Text), 1.4), face.TopLeft, face.BottomLeft);     // no edge where the face joins the room's wall
            if (inward != (1, 0)) ctx.DrawLine(new Pen(new SolidColorBrush(Text), 1.4), face.TopRight, face.BottomRight);
        }
        ctx.DrawRectangle(new SolidColorBrush(WallBg), null, tile);
        using (ctx.PushGeometryClip(RoundedRectGeometry(tile, 0))) HatchInk(ctx, tile);
        var rim = new Pen(new SolidColorBrush(Text), 1.6);
        if (inward != (0, 1)) ctx.DrawLine(rim, tile.BottomLeft, tile.BottomRight);
        if (inward != (0, -1)) ctx.DrawLine(rim, tile.TopLeft, tile.TopRight);
        if (inward != (-1, 0)) ctx.DrawLine(rim, tile.TopLeft, tile.BottomLeft);     // the edge that joins the room's wall has no rim
        if (inward != (1, 0)) ctx.DrawLine(rim, tile.TopRight, tile.BottomRight);
    }

    private static readonly LinearGradientBrush Face = new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Palette.WallFaceTop, 0), new GradientStop(Palette.WallFaceBottom, 1) },
    };

    private static readonly LinearGradientBrush Cast = new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Palette.Alpha(Palette.InkDeep, 70), 0), new GradientStop(Palette.Alpha(Palette.InkDeep, 0), 1) },
    };

    /// <summary>A wall or pillar as a block: hatched top lifted by its height, the face you see below it (darker, ink at the foot and corners), and what it casts on the floor in front.</summary>
    private void DrawBlock(DrawingContext ctx, CombatGridState s, int c, int r, double T, double k)
    {
        bool pillar = s.Terrain[c, r] == Terrain.Pillar && s.IsPlayable(c, r);
        var tile = new Rect(c * T, r * T, T, T);
        var top = tile;
        if (pillar) { var inset = Math.Max(2, Math.Round(3.5 * k * 1.5)); top = tile.Deflate(inset); }
        double sh = WallHeight * Sin, L = sh / Cos;
        bool south = pillar || !Wall(s, c, r + 1);
        bool floorSouth = south && r + 1 < s.Rows;
        if (floorSouth && sh > 0) ctx.DrawRectangle(Cast, null, new Rect(top.X, top.Bottom, top.Width, 5 + L));
        using var lift = ctx.PushTransform(Lift(sh));
        double rad = pillar ? 5 * k * 1.5 : 0;
        if (south && sh > 0)
        {
            var face = new Rect(top.X, top.Bottom, top.Width, L);
            ctx.DrawRectangle(Face, null, face);
            ctx.DrawLine(new Pen(new SolidColorBrush(Text), 1.8), face.BottomLeft, face.BottomRight);
            if (pillar || !Wall(s, c - 1, r)) ctx.DrawLine(new Pen(new SolidColorBrush(Text), 1.4), face.TopLeft, face.BottomLeft);
            if (pillar || !Wall(s, c + 1, r)) ctx.DrawLine(new Pen(new SolidColorBrush(Text), 1.4), face.TopRight, face.BottomRight);
        }
        ctx.DrawRectangle(new SolidColorBrush(WallBg), null, top, rad, rad);
        using (ctx.PushGeometryClip(RoundedRectGeometry(top, rad))) HatchInk(ctx, top);
        var rim = new Pen(new SolidColorBrush(Text), 1.6);
        if (pillar) { ctx.DrawRectangle(null, rim, top, rad, rad); return; }
        if (!Wall(s, c, r - 1)) ctx.DrawLine(rim, top.TopLeft, top.TopRight);
        if (!Wall(s, c, r + 1)) ctx.DrawLine(rim, top.BottomLeft, top.BottomRight);
        if (!Wall(s, c - 1, r)) ctx.DrawLine(rim, top.TopLeft, top.BottomLeft);
        if (!Wall(s, c + 1, r)) ctx.DrawLine(rim, top.TopRight, top.BottomRight);
    }

    // -- cells -------------------------------------------------------------------------------------------------------

    private void DrawCell(DrawingContext ctx, CombatGridState s, int c, int r, double T, double k)
    {
        var t = s.Terrain[c, r];
        var ov = s.Overlays[c, r];
        if (t == Terrain.Door)
        {
            // an exit is a floor tile: it gets a mark like the rest of the floor
            if (_looks is not null) TileLooks.Draw(ctx, s, _looks[c, r], false, c, r, new Point(c * T, r * T), T, ContentBox(c, r, T));
            return;
        }
        // The grid line of a tile is its own 1 px strip on the left and top edge. Floor content (overlays, rubble, pillars, labels)
        // lives in the rest of the tile and never touches the line; walls and the ring span the whole tile, strip included, so
        // neighbouring walls merge into one hatched mass.
        if (t is Terrain.Wall or Terrain.Pillar) return;   // standing things: DrawStanding
        var box = ContentBox(c, r, T);

        if (t == Terrain.Rubble) ctx.DrawRectangle(new SolidColorBrush(RubbleBg), null, box);
        if (t is Terrain.Floor or Terrain.Rubble && _looks is not null)
            TileLooks.Draw(ctx, s, _looks[c, r], t == Terrain.Rubble, c, r, new Point(c * T, r * T), T, box);

        DrawOverlay(ctx, ov, box, k);
        if (s.IsPlayable(c, r) && HoverFade(c, r) is > 0 and var hover)
        {
            double h = Math.Clamp(hover, 0, 1);
            var fillAlpha = (byte)Math.Round(36 * h);
            if (fillAlpha > 0) ctx.DrawRectangle(new SolidColorBrush(Palette.Alpha(Palette.Ink, fillAlpha)), null, box);
            var edgeAlpha = (byte)Math.Round(70 * h);
            if (edgeAlpha > 0) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Palette.Alpha(Palette.Ink, edgeAlpha)), 1), new Rect(box.X + 0.5, box.Y + 0.5, box.Width - 1, box.Height - 1));
        }

        if (s.Labels[c, r] is { } label)
        {
            var f = Format(label, Math.Max(9, 15 * k), Palette.InkSoft, true);
            using (ctx.PushTransform(Upright(new Point(box.Right - 4.5 * k - f.Width / 2, box.Bottom))))
                ctx.DrawText(f, new Point(box.Right - 4.5 * k - f.Width, box.Bottom - f.Height));
        }
        if (s.StepNumbers[c, r] is > 0 and var step)
        {
            var d = Math.Max(14, 18 * k);
            var badge = new Rect(box.X + 3 * k, box.Y + 3 * k, d, d);
            using (ctx.PushTransform(Upright(badge.Center)))
            {
                ctx.DrawEllipse(new SolidColorBrush(Text), null, badge.Center, d / 2, d / 2);
                DrawCentered(ctx, step.ToString(), Math.Max(10, 13 * k), Dark, badge);
            }
        }
    }

    /// <summary>Rubble: seven small irregular stones scattered over the tile, the same for the same tile every time (kit "Combat grid").</summary>
    private static void DrawStones(DrawingContext ctx, Rect box, int c, int r, double k)
    {
        k *= 1.5;   // the kit draws on a 32 px tile; k is relative to the older 48 px tile
        var rng = new Random(c * 7919 + r * 104729 + 17);
        var fill = new SolidColorBrush(Palette.Pebble);
        var pen = new Pen(new SolidColorBrush(Text), Math.Max(0.7, 0.9 * k), lineJoin: PenLineJoin.Round);
        for (var i = 0; i < 7; i++)
        {
            double cx = box.X + (4 + rng.NextDouble() * 24) * k, cy = box.Y + (4 + rng.NextDouble() * 20) * k, radius = (1.8 + rng.NextDouble() * 2.2) * k;
            int n = 5 + rng.Next(3);
            var g = new StreamGeometry();
            using (var gc = g.Open())
            {
                for (var j = 0; j < n; j++)
                {
                    double ang = (j + rng.NextDouble() * 0.4) / n * Math.PI * 2, rad = radius * (0.7 + rng.NextDouble() * 0.4);
                    var pt = new Point(cx + Math.Cos(ang) * rad, cy + Math.Sin(ang) * rad);
                    if (j == 0) gc.BeginFigure(pt, true); else gc.LineTo(pt);
                }
                gc.EndFigure(true);
            }
            ctx.DrawGeometry(fill, pen, g);
        }
    }

    private static void DrawOverlay(DrawingContext ctx, CellOverlay ov, Rect box, double k)
    {
        if (ov == CellOverlay.None) return;
        void Fill(Color c) => ctx.DrawRectangle(new SolidColorBrush(c), null, box);
        void Edge(Color c) => ctx.DrawRectangle(null, new Pen(new SolidColorBrush(c), 1), new Rect(box.X + 0.5, box.Y + 0.5, box.Width - 1, box.Height - 1));

        if (ov.HasFlag(CellOverlay.Reach)) { Fill(Palette.Alpha(Palette.Lapis, 46)); Edge(Palette.Alpha(Palette.Lapis, 120)); }
        if (ov.HasFlag(CellOverlay.Dash)) { Fill(Palette.Alpha(Palette.Gilt, 46)); Edge(Palette.Alpha(Palette.Gilt, 130)); }
        if (ov.HasFlag(CellOverlay.Approach)) { Fill(Palette.Alpha(Palette.Approach, 70)); Edge(Palette.Alpha(Palette.Approach, 190)); }
        if (ov.HasFlag(CellOverlay.ApproachBest))
        {
            Fill(Palette.Alpha(Palette.Approach, 110));
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Palette.ApproachEdge), 2.5), new Rect(box.X + 1.5, box.Y + 1.5, box.Width - 3, box.Height - 3));
        }
        if (ov.HasFlag(CellOverlay.Area)) Fill(Palette.Alpha(Palette.Rubric, 51));
        if (ov.HasFlag(CellOverlay.AllyAura)) { Fill(Palette.Alpha(Palette.Verdigris, 46)); Edge(Palette.Alpha(Palette.Verdigris, 130)); }
        if (ov.HasFlag(CellOverlay.NoLos)) Hatch(ctx, box, Palette.Alpha(Palette.Rubric, 153));
        if (ov.HasFlag(CellOverlay.EnemyAura)) { Hatch(ctx, box, Palette.Alpha(Palette.Rubric, 120)); Edge(Palette.Alpha(Palette.Rubric, 150)); }
    }

    private static void DrawMoveContour(DrawingContext ctx, HashSet<(int Col, int Row)> cells, Color color, double width, double T)
    {
        if (cells.Count == 0) return;
        var pen = new Pen(new SolidColorBrush(color), width, lineCap: PenLineCap.Round);
        foreach (var (c, r) in cells)
        {
            double x0 = c * T, y0 = r * T, x1 = (c + 1) * T, y1 = (r + 1) * T;
            if (!cells.Contains((c, r - 1))) ctx.DrawLine(pen, new Point(x0, y0), new Point(x1, y0));
            if (!cells.Contains((c, r + 1))) ctx.DrawLine(pen, new Point(x0, y1), new Point(x1, y1));
            if (!cells.Contains((c - 1, r))) ctx.DrawLine(pen, new Point(x0, y0), new Point(x0, y1));
            if (!cells.Contains((c + 1, r))) ctx.DrawLine(pen, new Point(x1, y0), new Point(x1, y1));
        }
    }

    private static Geometry RoundedRectGeometry(Rect r, double radius) => new RectangleGeometry(r, radius, radius);

    /// <summary>Wall hatching: ink lines every 5 px at 45°, 1.6 px wide, clipped to the square. The lines are on one grid-wide
    /// lattice (x + y = n · 5√2 in board coordinates), not restarted per square, so neighbouring wall tiles continue each other's lines.</summary>
    private static void HatchInk(DrawingContext ctx, Rect box)
    {
        var pen = new Pen(new SolidColorBrush(Text), 1.6);
        var step = 5 * Math.Sqrt(2);
        var first = (int)Math.Ceiling((box.X + box.Y) / step);
        var last = (int)Math.Floor((box.Right + box.Bottom) / step);
        using (ctx.PushClip(box))
            for (var n = first; n <= last; n++)
            {
                var sum = n * step;
                ctx.DrawLine(pen, new Point(sum - box.Y, box.Y), new Point(sum - box.Bottom, box.Bottom));
            }
    }

    /// <summary>Overlay hatching: 45° stripes every 6 px on one grid-wide lattice (y - x = n · 6√2 in board coordinates), so
    /// neighbouring overlay squares continue each other's stripes.</summary>
    private static void Hatch(DrawingContext ctx, Rect box, Color colour)
    {
        var pen = new Pen(new SolidColorBrush(colour), 1.4);
        var step = 6 * Math.Sqrt(2);
        var first = (int)Math.Ceiling((box.Y - box.Right) / step);
        var last = (int)Math.Floor((box.Bottom - box.X) / step);
        using (ctx.PushClip(box))
            for (var n = first; n <= last; n++)
            {
                var d = n * step;
                ctx.DrawLine(pen, new Point(box.X, box.X + d), new Point(box.Right, box.Right + d));
            }
    }

    // -- doors -------------------------------------------------------------------------------------------------------

    private void DrawDoors(DrawingContext ctx, CombatGridState s, double T, double k)
    {
        // exits are regular floor tiles: nothing to draw (no door fill, dotted line or entry arrow)
    }

    // -- attack, path, units -----------------------------------------------------------------------------------------

    private void DrawChip(DrawingContext ctx, string text, Point at, Color bg, Color fg, double minWidth, double k)
    {
        var size = Math.Max(11, 14 * k);
        var f = Format(text, size, fg, true);
        var w = Math.Max(minWidth * Math.Max(k, 0.8), f.Width + 12);
        var h = Math.Max(16, 20 * k);
        using var up = ctx.PushTransform(Upright(at));
        ctx.DrawRectangle(new SolidColorBrush(bg), null, new Rect(at.X, at.Y, w, h), 2, 2);
        ctx.DrawText(f, new Point(at.X + (w - f.Width) / 2, at.Y + (h - f.Height) / 2));
    }

    /// <summary>A label on the board (kit): paper, a 1 px rule and italic bold text in one colour: green for a hit chance, ink-soft for no line of sight.</summary>
    private void DrawLabel(DrawingContext ctx, string text, Point at, Color colour, double minWidth, double k)
    {
        var size = Math.Max(11, 13 * k);
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        var f = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Italic, FontWeight.Bold), size, new SolidColorBrush(colour));
        var w = Math.Max(minWidth * Math.Max(k, 0.8), f.Width + 16 * k);
        var h = Math.Max(16, 20 * k);
        using var up = ctx.PushTransform(Upright(at));
        ctx.DrawRectangle(new SolidColorBrush(Paper), new Pen(new SolidColorBrush(colour), 1), new Rect(at.X, at.Y, w, h));
        ctx.DrawText(f, new Point(at.X + (w - f.Width) / 2, at.Y + (h - f.Height) / 2));
    }

    private void DrawAttackFloor(DrawingContext ctx, AttackPreview a, double T, double k)
    {
        k *= 1.5;   // the kit draws on a 32 px tile; k is relative to the older 48 px tile
        var side = a.BurstSize * T;
        var burst = new Rect((a.BurstCol - a.BurstSize / 2) * T, (a.BurstRow - a.BurstSize / 2) * T, side, side);
        var rule = Math.Max(1.2, 1.5 * k);
        if (a.BurstSize > 0) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Ember), rule, new DashStyle([6 / 1.5, 4 / 1.5], 0)), burst);
    }

    private void DrawAttackLabels(DrawingContext ctx, AttackPreview a, double T, double k)
    {
        k *= 1.5;
        var target = Center(a.ToCol, a.ToRow, T);
        if (!string.IsNullOrEmpty(a.HitChance))
            DrawLabel(ctx, a.HitChance.EndsWith('%') ? a.HitChance + " to hit" : a.HitChance, new Point(target.X + 18 * k, target.Y - 28 * k), Verdigris, 80, k);
        if (!string.IsNullOrEmpty(a.NoLosText))
            DrawLabel(ctx, a.NoLosText == "no LOS" ? "no line of sight" : a.NoLosText, new Point(a.NoLosCol * T + 2 * k, a.NoLosRow * T + 4 * k), Palette.NoSightInk, 108, k);
    }

    /// <summary>The aim line: black when the power can be used from here, red when it cannot be this turn, green up to the first square the hero can use it from and black after it.</summary>
    private void DrawAim(DrawingContext ctx, AimLine a, double T, double k)
    {
        k *= 1.5;
        double w = Math.Max(2, 2.2 * k);
        var from = Center(a.FromCol, a.FromRow, T);
        var to = Center(a.ToCol, a.ToRow, T);
        Pen LinePen(Color c) => new(new SolidColorBrush(c), w, lineCap: PenLineCap.Round);
        var black = Palette.Black;
        switch (a.Kind)
        {
            case AimLineKind.Red: DrawStroke(ctx, LinePen(Red), from, to, 0, 1, a.Arc, T); break;
            case AimLineKind.Black: DrawStroke(ctx, LinePen(black), from, to, 0, 1, a.Arc, T); break;
            default:
                var split = Center(a.SplitCol, a.SplitRow, T);
                var len = Math.Max(1e-6, Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2)));
                var ts = Math.Clamp(Math.Sqrt(Math.Pow(split.X - from.X, 2) + Math.Pow(split.Y - from.Y, 2)) / len, 0, 1);
                DrawStroke(ctx, LinePen(black), from, to, ts, 1, a.Arc, T);
                DrawStroke(ctx, LinePen(Verdigris), from, to, 0, ts, a.Arc, T);
                break;
        }
    }

    /// <summary>The part [t0, t1] of the line from to to. A straight line, or for a distance attack a volley: a parabola that rises on screen by a quarter of its length
    /// (at least 0.7 tile). A shot that runs up or down the screen would hide its own arc, so it also bows sideways, more the more vertical it is.</summary>
    private void DrawStroke(DrawingContext ctx, Pen pen, Point from, Point to, double t0, double t1, bool arc, double T)
    {
        if (t1 <= t0) return;
        if (!arc) { ctx.DrawLine(pen, Lerp(from, to, t0), Lerp(from, to, t1)); return; }
        // the line of attack itself stays visible, dotted, so a wall or pillar in the way explains a blocked shot
        var dim = pen.Brush is ISolidColorBrush sb ? new SolidColorBrush(sb.Color, 0.45) : pen.Brush;
        var dotted = new Pen(dim, Math.Max(1.2, pen.Thickness * 0.6), new DashStyle([1.0, 2.5], 0), PenLineCap.Round);
        ctx.DrawLine(dotted, Lerp(from, to, t0), Lerp(from, to, t1));
        double cos = Math.Max(0.2, Cos);
        double sx = to.X - from.X, sy = (to.Y - from.Y) * cos;   // the chord as seen on screen
        double len = Math.Sqrt(sx * sx + sy * sy);
        if (len < 1e-6) return;
        double lift = Math.Min(Math.Max(0.6 * T, 0.12 * len), 1.6 * T);
        double vertical = Math.Abs(sy) / len;   // 0 across the screen, 1 straight up or down
        double bow = lift * 0.8 * vertical * vertical;
        double side = sx >= 0 ? 1 : -1;
        // quadratic Bezier whose peak is offset by (bow, -lift) on screen; the control point is twice that, back in ground units
        var ctrl = new Point((from.X + to.X) / 2 + side * 2 * bow, (from.Y + to.Y) / 2 - 2 * lift / cos);
        Point At(double t) => new((1 - t) * (1 - t) * from.X + 2 * (1 - t) * t * ctrl.X + t * t * to.X, (1 - t) * (1 - t) * from.Y + 2 * (1 - t) * t * ctrl.Y + t * t * to.Y);
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            gc.BeginFigure(At(t0), false);
            const int steps = 24;
            for (var i = 1; i <= steps; i++) gc.LineTo(At(t0 + (t1 - t0) * i / steps));
            gc.EndFigure(false);
        }
        ctx.DrawGeometry(null, pen, g);
    }

    private static Point Lerp(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    /// <summary>The tile without its grid line strip (left and top, 1 px): where floor content is drawn.</summary>
    private static Rect ContentBox(int c, int r, double T) => new(c * T + 1, r * T + 1, T - 1, T - 1);

    private static Point Center(int c, int r, double T) => new(c * T + (T + 1) / 2, r * T + (T + 1) / 2);

    private void DrawPath(DrawingContext ctx, GridPath p, double T, double k)
    {
        if (p.Steps.Count == 0) return;
        var pen = new Pen(new SolidColorBrush(Text), Math.Max(2, 3 * k), new DashStyle([8.0 / 3, 6.0 / 3], 0), PenLineCap.Round, PenLineJoin.Round);
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            gc.BeginFigure(Center(p.StartCol, p.StartRow, T), false);
            foreach (var (c, r) in p.Steps) gc.LineTo(Center(c, r, T));
            gc.EndFigure(false);
        }
        ctx.DrawGeometry(null, pen, g);
        var (dc, dr) = p.Steps[^1];
        var rad = 19 * k;
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Text), Math.Max(2, 3 * k)), Center(dc, dr, T), rad, rad);
    }

    /// <summary>A unit (kit "Combat grid"): a hero is a paper rounded square ruled in his colour with his letter, the one acting is solid with a paper ring; a creature is a rubric disc with a skull.
    /// On the tilted board a token is a slab: its footprint stacked one screen pixel at a time up to the token height, then the face on top with its letter or skull kept upright. The HP bar stays on the floor in front.</summary>
    private void DrawUnit(DrawingContext ctx, GridUnit u, double T, double k)
    {
        k *= 1.5;   // the kit draws on a 32 px tile; k is relative to the older 48 px tile
        double x0 = u.Col * T, y0 = u.Row * T;
        double cx = x0 + 16 * k;
        var frac = Math.Clamp(u.HpFraction, 0, 1);
        var bar = new Rect(cx - 11 * k, y0 + 27 * k, 22 * k, Math.Max(3, 3 * k));
        string hp = u.Side == UnitSide.Hero ? (u.HpFraction > 0.5 ? Palette.Hex.Verdigris : u.HpFraction > 0.25 ? Palette.Hex.GiltInk : Palette.Hex.Rubric) : Palette.Hex.Rubric;
        var ink = new Pen(new SolidColorBrush(Text), Math.Max(1, 1.2 * k));
        double h = WallHeight / 2 * Sin;                       // token height on screen
        int steps = (int)Math.Round(h);

        if (u.Side == UnitSide.Hero)
        {
            var tint = Pigments.For(u.Tint);
            var token = new Rect(x0 + 4 * k, y0 + 3 * k, 24 * k, 24 * k);
            var side = u.IsActive ? Darken(tint, .55) : Palette.TokenSide;
            for (var i = 0; i <= steps; i++)
                using (ctx.PushTransform(Lift(i)))
                    ctx.DrawRectangle(new SolidColorBrush(side), ink, token, 5 * k, 5 * k, i == 0 ? BoxShadows.Parse("0 3 6 0 #66231508") : default);
            using var top = ctx.PushTransform(Lift(h));
            if (u.IsActive)
            {
                ctx.DrawRectangle(new SolidColorBrush(tint), ink, token, 5 * k, 5 * k);
                ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Paper), 1), new Rect(token.X + 2.5 * k, token.Y + 2.5 * k, 19 * k, 19 * k), 3.5 * k, 3.5 * k);
            }
            else ctx.DrawRectangle(new SolidColorBrush(Paper), new Pen(new SolidColorBrush(Color.FromArgb(153, tint.R, tint.G, tint.B)), Math.Max(1.2, 1.5 * k)), token, 5 * k, 5 * k);
            using (ctx.PushTransform(Upright(token.Center)))
                DrawCentered(ctx, u.Letter, Math.Max(11, 14 * k), u.IsActive ? Dark : Palette.InkSoft, token);
        }
        else
        {
            var centre = new Point(cx, y0 + 14 * k);
            var side = Darken(Red, .55);
            for (var i = 0; i <= steps; i++)
                using (ctx.PushTransform(Lift(i)))
                    ctx.DrawEllipse(new SolidColorBrush(side), ink, centre, 12 * k, 12 * k);
            using var top = ctx.PushTransform(Lift(h));
            ctx.DrawEllipse(new SolidColorBrush(Red), ink, centre, 12 * k, 12 * k);
            var ik = (u.AttackIcons is not null ? 0.45 : 0.667) * k;
            var iconPen = new Pen(new SolidColorBrush(Palette.BadgeInk), 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            using (ctx.PushTransform(Upright(centre)))
            {
                using (ctx.PushTransform(Matrix.CreateScale(ik, ik) * Matrix.CreateTranslation(centre.X - 12 * ik, centre.Y - 12 * ik)))
                    ctx.DrawGeometry(null, iconPen, Skull);
                if (u.AttackIcons is { } ai)
                {
                    var ak = 0.27 * k; // ~6.5 * k icon around the skull
                    void Corner(Geometry g, double dx, double dy)
                    {
                        using (ctx.PushTransform(Matrix.CreateScale(ak, ak) * Matrix.CreateTranslation(centre.X + dx - 12 * ak, centre.Y + dy - 12 * ak)))
                            ctx.DrawGeometry(null, iconPen, g);
                    }
                    if (ai.Support) Corner(ShieldIcon, 5.8 * k, -5.2 * k);
                    if (ai.Magic)   Corner(WandIcon,  -5.8 * k, -5.2 * k);
                    if (ai.Melee)   Corner(SwordIcon, -5.8 * k,  5.2 * k);
                    if (ai.Ranged)  Corner(BowIcon,    5.8 * k,  5.2 * k);
                }
            }
        }
        using (ctx.PushTransform(Upright(bar.TopLeft)))
        {
            ctx.DrawRectangle(new SolidColorBrush(Paper), new Pen(new SolidColorBrush(Text), 0.6), bar);
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse(hp)), null, new Rect(bar.X, bar.Y, bar.Width * frac, bar.Height));
        }
    }

    private static Color Darken(Color c, double f) => Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));
}
