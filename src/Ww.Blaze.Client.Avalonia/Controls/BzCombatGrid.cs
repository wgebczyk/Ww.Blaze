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

    private static readonly Geometry Skull = Geometry.Parse("M12 3 C7 3 5 7 5 10 C5 13 7 14 8 15 V19 H16 V15 C17 14 19 13 19 10 C19 7 17 3 12 3 Z M9.5 11 H9.6 M14.5 11 H14.6");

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

        if (t == Terrain.Rubble)
        {
            var flip = (c + r) % 2 != 0;
            var m = Matrix.CreateScale(box.Width / 36.0, box.Height / 36.0);
            if (flip) m = Matrix.CreateScale(-1, 1) * Matrix.CreateTranslation(36, 0) * m;
            using (ctx.PushTransform(m * Matrix.CreateTranslation(box.X, box.Y)))
                foreach (var (points, fill) in RubblePolys)
                {
                    var g = new StreamGeometry();
                    using (var gc = g.Open())
                    {
                        var pts = points.Split(' ').Select(p => p.Split(',')).Select(p => new Point(double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture))).ToArray();
                        gc.BeginFigure(pts[0], true);
                        foreach (var pt in pts.Skip(1)) gc.LineTo(pt);
                        gc.EndFigure(true);
                    }
                    ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#c9b285")), new Pen(new SolidColorBrush(Text), 1.2, lineJoin: PenLineJoin.Round), g);
                }
        }

        if (s.Labels[c, r] is { } label)
        {
            var f = Format(label, Math.Max(10, 14 * k), Text, true);
            ctx.DrawText(f, new Point(box.Right - 3 * k - f.Width, box.Bottom - f.Height + 1 * k));
        }
        if (s.StepNumbers[c, r] is > 0 and var step)
        {
            var d = Math.Max(14, 18 * k);
            var badge = new Rect(box.X + 3 * k, box.Y + 3 * k, d, d);
            ctx.DrawEllipse(new SolidColorBrush(Text), null, badge.Center, d / 2, d / 2);
            DrawCentered(ctx, step.ToString(), Math.Max(10, 13 * k), Dark, badge);
        }
    }

    private static void DrawOverlay(DrawingContext ctx, CellOverlay ov, Rect box, double k)
    {
        if (ov == CellOverlay.None) return;
        void Fill(Color c) => ctx.DrawRectangle(new SolidColorBrush(c), null, box);
        void Edge(Color c) => ctx.DrawRectangle(null, new Pen(new SolidColorBrush(c), 1), new Rect(box.X + 0.5, box.Y + 0.5, box.Width - 1, box.Height - 1));

        if (ov.HasFlag(CellOverlay.Reach)) { Fill(Color.FromArgb(46, 47, 74, 122)); Edge(Color.FromArgb(120, 47, 74, 122)); }
        if (ov.HasFlag(CellOverlay.Dash)) { Fill(Color.FromArgb(46, 168, 128, 31)); Edge(Color.FromArgb(130, 168, 128, 31)); }
        if (ov.HasFlag(CellOverlay.Area)) { Fill(Color.FromArgb(51, 158, 42, 31)); Edge(Color.FromArgb(150, 158, 42, 31)); }
        if (ov.HasFlag(CellOverlay.AllyAura)) { Fill(Color.FromArgb(46, 63, 107, 78)); Edge(Color.FromArgb(130, 63, 107, 78)); }
        if (ov.HasFlag(CellOverlay.NoLos)) { Hatch(ctx, box, Color.FromArgb(153, 158, 42, 31)); Edge(Color.FromArgb(150, 158, 42, 31)); }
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

    private void DrawAttack(DrawingContext ctx, AttackPreview a, double T, double k)
    {
        var side = a.BurstSize * T;
        var burst = new Rect((a.BurstCol - a.BurstSize / 2) * T, (a.BurstRow - a.BurstSize / 2) * T, side, side);
        if (a.BurstSize > 0) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Ember), 2, new DashStyle([4, 4], 0)), burst);
        var dash = new Pen(new SolidColorBrush(Text), Math.Max(2, 3 * k), new DashStyle([8.0 / 3, 6.0 / 3], 0), PenLineCap.Round);
        ctx.DrawLine(dash, Center(a.FromCol, a.FromRow, T), Center(a.ToCol, a.ToRow, T));
        if (!string.IsNullOrEmpty(a.HitChance)) DrawChip(ctx, a.HitChance, new Point((a.FromCol + 3) * T - 4 * k, (a.FromRow) * T - 26 * k), Text, Dark, 48, k);
        if (!string.IsNullOrEmpty(a.NoLosText)) DrawChip(ctx, a.NoLosText, new Point(a.NoLosCol * T - 4 * k, a.NoLosRow * T + 4 * k), Red, Dark, 56, k);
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

    private void DrawUnit(DrawingContext ctx, GridUnit u, double T, double k)
    {
        var x = u.Col * T + 0.5 + 5 * k; // +0.5: centred in the content box, beside the line strip
        var y = u.Row * T + 0.5 + 8 * k;
        var w = 38 * k;
        // HP bar above the token.
        var barH = Math.Max(3, 4 * k);
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, 255, 250, 235)), new Pen(new SolidColorBrush(Text), 1), new Rect(x, u.Row * T + 0.5 + 2 * k, w, barH));
        var hp = u.Side == UnitSide.Hero ? (u.HpFraction > 0.5 ? "#3f6b4e" : u.HpFraction > 0.25 ? "#7a5c12" : "#9e2a1f") : "#9e2a1f";
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(hp)), null, new Rect(x, u.Row * T + 0.5 + 2 * k, w * Math.Clamp(u.HpFraction, 0, 1), barH));

        var border = Math.Max(2, 3 * k);
        var token = new Rect(x + border / 2, y + border / 2, w - border, w - border);
        if (u.Side == UnitSide.Hero)
        {
            var tint = Color.Parse(u.Tint);
            if (u.IsActive) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 201, 150, 40)), 5 * k), new Rect(x - 1, y - 1, w + 2, w + 2), 11 * k, 11 * k);
            ctx.DrawRectangle(new SolidColorBrush(tint), new Pen(new SolidColorBrush(u.IsActive ? Gilt : Text), Math.Max(1.5, 2 * k)), token, 8 * k, 8 * k);
            DrawCentered(ctx, u.Letter, Math.Max(11, 19 * k), Dark, new Rect(x, y, w, w));
        }
        else
        {
            ctx.DrawEllipse(new SolidColorBrush(Red), new Pen(new SolidColorBrush(Text), Math.Max(1.5, 2 * k)), token.Center, token.Width / 2, token.Height / 2);
            var icon = 22 * k;
            var ik = icon / 24;
            using (ctx.PushTransform(Matrix.CreateScale(ik, ik) * Matrix.CreateTranslation(x + (w - icon) / 2, y + (w - icon) / 2)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Dark), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Skull);
        }
    }
}
