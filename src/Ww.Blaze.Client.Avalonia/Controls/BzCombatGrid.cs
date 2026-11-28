using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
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

    static BzCombatGrid()
    {
        AffectsRender<BzCombatGrid>(StateProperty, TileSizeProperty);
        AffectsMeasure<BzCombatGrid>(StateProperty, TileSizeProperty);
    }

    public CombatGridState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }

    /// <summary>The square under the pointer as (column, row) of the drawn grid, or null off the grid.</summary>
    public (int Col, int Row)? SquareAt(Point p)
    {
        if (State is not { } s || p.X < 0 || p.Y < 0) return null;
        int c = (int)(p.X / TileSize), r = (int)(p.Y / TileSize);
        return c < s.Columns && r < s.Rows ? (c, r) : null;
    }

    /// <summary>Raised with the square (drawn grid coordinates) the left button went down on.</summary>
    public event Action<int, int>? SquarePressed;

    /// <summary>Raised when the pointer moves to another square, or off the grid (null).</summary>
    public event Action<(int Col, int Row)?>? SquareHovered;

    private (int, int)? _hovered;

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
        SquareHovered?.Invoke(sq);
    }

    protected override void OnPointerExited(global::Avalonia.Input.PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hovered is null) return;
        _hovered = null;
        SquareHovered?.Invoke(null);
    }
    public double TileSize { get => GetValue(TileSizeProperty); set => SetValue(TileSizeProperty, value); }

    protected override Size MeasureOverride(Size available) =>
        State is { } s ? new Size(s.Columns * TileSize, s.Rows * TileSize) : default;

    // -- colours of the board ----------------------------------------------------------------------------------------

    // Parchment kit: the room is vellum, walls are hatched in ink, overlays are pigments.
    private static readonly Color FloorBg = Color.Parse("#ece0c0");
    private static readonly Color FloorLine = Color.FromArgb(36, 43, 33, 24);
    private static readonly Color WallBg = Color.Parse("#cdbb93");
    private static readonly Color RubbleBg = Color.FromArgb(26, 90, 62, 30);
    private static readonly Color DoorBg = Color.Parse("#e9d9b0");
    private static readonly Color Gilt = Color.Parse("#a8801f");
    private static readonly Color Red = Color.Parse("#9e2a1f");
    private static readonly Color Ember = Color.Parse("#9e2a1f");
    private static readonly Color Lapis = Color.Parse("#2f4a7a");
    private static readonly Color Verdigris = Color.Parse("#3f6b4e");
    private static readonly Color Text = Color.Parse("#2b2118");
    private static readonly Color Dark = Color.Parse("#f7ecd2");
    private static readonly Color Paper = Color.Parse("#efe3c6");

    private static readonly Geometry Skull = Geometry.Parse("M12 4 C8 4 5 7 5 10.5 C5 13 6.5 14 7.5 14.8 V18 H16.5 V14.8 C17.5 14 19 13 19 10.5 C19 7 16 4 12 4 Z M9.5 10.5 a1.4 1.4 0 1 0 0.01 0 M14.5 10.5 a1.4 1.4 0 1 0 0.01 0 M10.5 18 V16 M13.5 18 V16");

    private static readonly (string Points, string Fill)[] RubblePolys =
    [
        ("5,24 12,18 19,22 16,30 8,31", "#6b5c4b"),
        ("19,11 27,8 31,16 24,20", "#5a4d3f"),
        ("22,25 30,23 33,31 25,33", "#7a6a57"),
        ("5,7 12,5 14,12 7,14", "#5a4d3f"),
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
        ctx.DrawRectangle(new SolidColorBrush(FloorBg), null, new Rect(0, 0, s.Columns * T, s.Rows * T));

        // Floor grid lines.
        var linePen = new Pen(new SolidColorBrush(FloorLine), 1);
        for (var c = 0; c <= s.Columns; c++) ctx.DrawLine(linePen, new Point(c * T + 0.5, 0), new Point(c * T + 0.5, s.Rows * T));
        for (var r = 0; r <= s.Rows; r++) ctx.DrawLine(linePen, new Point(0, r * T + 0.5), new Point(s.Columns * T, r * T + 0.5));

        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
                DrawCell(ctx, s, c, r, T, k);

        // Red ring around the field.
        var ringW = Math.Max(2, 3 * k);
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Text), 1.5), new Rect(0.75, 0.75, s.Columns * T - 1.5, s.Rows * T - 1.5));

        DrawDoors(ctx, s, T, k);
        if (s.Attack is { } a) DrawAttack(ctx, a, T, k);
        if (s.Aim is { } aim) DrawAim(ctx, aim, T, k);
        if (s.Path is { } p) DrawPath(ctx, p, T, k);
        foreach (var u in s.Units) DrawUnit(ctx, u, T, k);
    }

    // -- cells -------------------------------------------------------------------------------------------------------

    private void DrawCell(DrawingContext ctx, CombatGridState s, int c, int r, double T, double k)
    {
        var t = s.Terrain[c, r];
        var ov = s.Overlays[c, r];
        if (t == Terrain.Door) return; // doors are drawn on top of the ring
        // The grid line of a tile is its own 1 px strip on the left and top edge. Floor content (overlays, rubble, pillars, labels)
        // lives in the rest of the tile and never touches the line; walls and the ring span the whole tile, strip included, so
        // neighbouring walls merge into one hatched mass.
        var wallLike = t == Terrain.Wall || (t == Terrain.Pillar && !s.IsPlayable(c, r));
        var box = wallLike ? new Rect(c * T, r * T, T, T) : ContentBox(c, r, T);

        if (t == Terrain.Pillar && s.IsPlayable(c, r))
        {
            // Centred in the tile's content box; a whole-pixel inset keeps both sides equal.
            var inset = Math.Max(2, Math.Round(3.5 * k));
            var pillar = new Rect(box.X + inset, box.Y + inset, box.Width - 2 * inset, box.Height - 2 * inset);
            ctx.DrawRectangle(new SolidColorBrush(WallBg), null, pillar, 5 * k, 5 * k);
            using (ctx.PushGeometryClip(RoundedRectGeometry(pillar, 5 * k)))
                HatchInk(ctx, pillar);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Text), 1.5), pillar, 5 * k, 5 * k);
        }
        else if (t is Terrain.Wall or Terrain.Pillar)
        {
            ctx.DrawRectangle(new SolidColorBrush(WallBg), null, box);
            HatchInk(ctx, box);
        }
        else if (t == Terrain.Rubble)
        {
            ctx.DrawRectangle(new SolidColorBrush(RubbleBg), null, box);
        }

        DrawOverlay(ctx, ov, box, k);

        if (t == Terrain.Rubble) DrawStones(ctx, box, c, r, k);

        if (s.Labels[c, r] is { } label)
        {
            var f = Format(label, Math.Max(9, 15 * k), Color.Parse("#5a4a38"), true);
            ctx.DrawText(f, new Point(box.Right - 4.5 * k - f.Width, box.Bottom - f.Height));
        }
        if (s.StepNumbers[c, r] is > 0 and var step)
        {
            var d = Math.Max(14, 18 * k);
            var badge = new Rect(box.X + 3 * k, box.Y + 3 * k, d, d);
            ctx.DrawEllipse(new SolidColorBrush(Text), null, badge.Center, d / 2, d / 2);
            DrawCentered(ctx, step.ToString(), Math.Max(10, 13 * k), Dark, badge);
        }
    }

    /// <summary>Rubble: seven small irregular stones scattered over the tile, the same for the same tile every time (kit "Combat grid").</summary>
    private static void DrawStones(DrawingContext ctx, Rect box, int c, int r, double k)
    {
        k *= 1.5;   // the kit draws on a 32 px tile; k is relative to the older 48 px tile
        var rng = new Random(c * 7919 + r * 104729 + 17);
        var fill = new SolidColorBrush(Color.Parse("#c9b285"));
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

        if (ov.HasFlag(CellOverlay.Reach)) { Fill(Color.FromArgb(46, 47, 74, 122)); Edge(Color.FromArgb(120, 47, 74, 122)); }
        if (ov.HasFlag(CellOverlay.Dash)) { Fill(Color.FromArgb(46, 168, 128, 31)); Edge(Color.FromArgb(130, 168, 128, 31)); }
        if (ov.HasFlag(CellOverlay.Approach)) { Fill(Color.FromArgb(70, 63, 140, 90)); Edge(Color.FromArgb(190, 63, 140, 90)); }
        if (ov.HasFlag(CellOverlay.ApproachBest))
        {
            Fill(Color.FromArgb(110, 63, 140, 90));
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(36, 96, 58)), 2.5), new Rect(box.X + 1.5, box.Y + 1.5, box.Width - 3, box.Height - 3));
        }
        if (ov.HasFlag(CellOverlay.Area)) Fill(Color.FromArgb(51, 158, 42, 31));
        if (ov.HasFlag(CellOverlay.AllyAura)) { Fill(Color.FromArgb(46, 63, 107, 78)); Edge(Color.FromArgb(130, 63, 107, 78)); }
        if (ov.HasFlag(CellOverlay.NoLos)) Hatch(ctx, box, Color.FromArgb(153, 158, 42, 31));
        if (ov.HasFlag(CellOverlay.EnemyAura)) { Hatch(ctx, box, Color.FromArgb(120, 158, 42, 31)); Edge(Color.FromArgb(150, 158, 42, 31)); }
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
        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
            {
                if (s.Terrain[c, r] != Terrain.Door) continue;
                var box = new Rect(c * T, r * T, T, T);
                var entry = s.EntryDoors.Contains((c, r));
                ctx.DrawRectangle(new SolidColorBrush(DoorBg), null, box);
                var vertical = r == 0 || r == s.Rows - 1; // doors in the top and bottom walls run left to right
                var gilt = new Pen(new SolidColorBrush(Gilt), 3 * Math.Max(k, 0.7), new DashStyle([5.0 / 3, 3.0 / 3], 0));
                if (vertical) ctx.DrawLine(gilt, new Point(box.X + 2, box.Center.Y), new Point(box.Right - 2, box.Center.Y));
                else ctx.DrawLine(gilt, new Point(box.Center.X, box.Y + 2), new Point(box.Center.X, box.Bottom - 2));
                if (entry)
                {
                    var g = new StreamGeometry();
                    using (var gc = g.Open())
                    {
                        gc.BeginFigure(new Point(box.Center.X - 4 * k * 1.5, box.Center.Y - 7 * k * 1.5), false);
                        gc.LineTo(new Point(box.Center.X + 4 * k * 1.5, box.Center.Y));
                        gc.LineTo(new Point(box.Center.X - 4 * k * 1.5, box.Center.Y + 7 * k * 1.5));
                        gc.EndFigure(false);
                    }
                    ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Paper), 6.5 * k * 1.1, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
                    ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#8a5a48")), 3.6 * k * 1.1, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
                }
            }
    }

    // -- attack, path, units -----------------------------------------------------------------------------------------

    private void DrawChip(DrawingContext ctx, string text, Point at, Color bg, Color fg, double minWidth, double k)
    {
        var size = Math.Max(11, 14 * k);
        var f = Format(text, size, fg, true);
        var w = Math.Max(minWidth * Math.Max(k, 0.8), f.Width + 12);
        var h = Math.Max(16, 20 * k);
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
        ctx.DrawRectangle(new SolidColorBrush(Paper), new Pen(new SolidColorBrush(colour), 1), new Rect(at.X, at.Y, w, h));
        ctx.DrawText(f, new Point(at.X + (w - f.Width) / 2, at.Y + (h - f.Height) / 2));
    }

    private void DrawAttack(DrawingContext ctx, AttackPreview a, double T, double k)
    {
        k *= 1.5;   // the kit draws on a 32 px tile; k is relative to the older 48 px tile
        var side = a.BurstSize * T;
        var burst = new Rect((a.BurstCol - a.BurstSize / 2) * T, (a.BurstRow - a.BurstSize / 2) * T, side, side);
        var rule = Math.Max(1.2, 1.5 * k);
        if (a.BurstSize > 0) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Ember), rule, new DashStyle([6 / 1.5, 4 / 1.5], 0)), burst);
        var target = Center(a.ToCol, a.ToRow, T);
        if (!string.IsNullOrEmpty(a.HitChance))
            DrawLabel(ctx, a.HitChance.EndsWith('%') ? a.HitChance + " to hit" : a.HitChance, new Point(target.X + 18 * k, target.Y - 28 * k), Verdigris, 80, k);
        if (!string.IsNullOrEmpty(a.NoLosText))
            DrawLabel(ctx, a.NoLosText == "no LOS" ? "no line of sight" : a.NoLosText, new Point(a.NoLosCol * T + 2 * k, a.NoLosRow * T + 4 * k), Color.Parse("#6d604c"), 108, k);
    }

    /// <summary>The aim line: black when the power can be used from here, red when it cannot be this turn, green up to the first square the hero can use it from and black after it.</summary>
    private void DrawAim(DrawingContext ctx, AimLine a, double T, double k)
    {
        k *= 1.5;
        double w = Math.Max(2, 2.2 * k);
        var from = Center(a.FromCol, a.FromRow, T);
        var to = Center(a.ToCol, a.ToRow, T);
        Pen LinePen(Color c) => new(new SolidColorBrush(c), w, lineCap: PenLineCap.Round);
        var black = Color.Parse("#1b1510");
        switch (a.Kind)
        {
            case AimLineKind.Red: ctx.DrawLine(LinePen(Red), from, to); break;
            case AimLineKind.Black: ctx.DrawLine(LinePen(black), from, to); break;
            default:
                var split = Center(a.SplitCol, a.SplitRow, T);
                ctx.DrawLine(LinePen(black), split, to);
                ctx.DrawLine(LinePen(Verdigris), from, split);
                break;
        }
    }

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
        DrawChip(ctx, p.Chip, new Point((dc + 1) * T + 4 * k, dr * T - 26 * k + T * 0.0), Text, Dark, 0, k);
    }

    /// <summary>A unit (kit "Combat grid"): a hero is a paper rounded square ruled in his colour with his letter, the one acting is solid with a paper ring; a creature is a rubric disc with a skull. The HP bar sits under the token.</summary>
    private void DrawUnit(DrawingContext ctx, GridUnit u, double T, double k)
    {
        k *= 1.5;   // the kit draws on a 32 px tile; k is relative to the older 48 px tile
        double x0 = u.Col * T, y0 = u.Row * T;
        double cx = x0 + 16 * k;
        var frac = Math.Clamp(u.HpFraction, 0, 1);
        var bar = new Rect(cx - 11 * k, y0 + 27 * k, 22 * k, Math.Max(3, 3 * k));
        string hp = u.Side == UnitSide.Hero ? (u.HpFraction > 0.5 ? "#3f6b4e" : u.HpFraction > 0.25 ? "#7a5c12" : "#9e2a1f") : "#9e2a1f";

        if (u.Side == UnitSide.Hero)
        {
            var tint = Pigments.For(u.Tint);
            var token = new Rect(x0 + 4 * k, y0 + 3 * k, 24 * k, 24 * k);
            if (u.IsActive)
            {
                ctx.DrawRectangle(new SolidColorBrush(tint), new Pen(new SolidColorBrush(Text), Math.Max(1, 1.2 * k)), token, 5 * k, 5 * k);
                ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Paper), 1), new Rect(token.X + 2.5 * k, token.Y + 2.5 * k, 19 * k, 19 * k), 3.5 * k, 3.5 * k);
                DrawCentered(ctx, u.Letter, Math.Max(11, 14 * k), Dark, token);
            }
            else
            {
                ctx.DrawRectangle(new SolidColorBrush(Paper), new Pen(new SolidColorBrush(Color.FromArgb(153, tint.R, tint.G, tint.B)), Math.Max(1.2, 1.5 * k)), token, 5 * k, 5 * k);
                DrawCentered(ctx, u.Letter, Math.Max(11, 14 * k), Color.Parse("#5a4a38"), token);
            }
        }
        else
        {
            var centre = new Point(cx, y0 + 14 * k);
            ctx.DrawEllipse(new SolidColorBrush(Red), new Pen(new SolidColorBrush(Text), Math.Max(1, 1.2 * k)), centre, 12 * k, 12 * k);
            var ik = 0.667 * k;
            using (ctx.PushTransform(Matrix.CreateScale(ik, ik) * Matrix.CreateTranslation(centre.X - 8 * k, centre.Y - 8 * k)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#f3e6c4")), 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Skull);
        }
        ctx.DrawRectangle(new SolidColorBrush(Paper), new Pen(new SolidColorBrush(Text), 0.6), bar);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(hp)), null, new Rect(bar.X, bar.Y, bar.Width * frac, bar.Height));
    }
}
