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

    private static readonly Color FloorBg = Color.Parse("#1a1510");
    private static readonly Color FloorLine = Color.Parse("#262018");
    private static readonly Color RingWall = Color.Parse("#3a1f1b");
    private static readonly Color InnerWall = Color.Parse("#4d4135");
    private static readonly Color RubbleBg = Color.Parse("#211a13");
    private static readonly Color DoorBg = Color.Parse("#120f0c");
    private static readonly Color EntryBg = Color.Parse("#2d2018");
    private static readonly Color Jamb = Color.Parse("#d2c3ab");
    private static readonly Color Red = Color.Parse("#e0604f");
    private static readonly Color Ember = Color.Parse("#e8833a");
    private static readonly Color Text = Color.Parse("#efe6d6");
    private static readonly Color Dark = Color.Parse("#14110f");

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
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Red), ringW), new Rect(ringW / 2, ringW / 2, s.Columns * T - ringW, s.Rows * T - ringW));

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
        var box = new Rect(c * T, r * T, T, T);
        if (t == Terrain.Door) return; // doors are drawn on top of the ring

        if (t is Terrain.Wall or Terrain.Pillar)
        {
            var ring = !s.IsPlayable(c, r);
            ctx.DrawRectangle(new SolidColorBrush(ring ? RingWall : InnerWall), null, box);
        }
        else if (t == Terrain.Rubble)
        {
            ctx.DrawRectangle(new SolidColorBrush(RubbleBg), null, box);
        }

        DrawOverlay(ctx, ov, box, k);

        if (t == Terrain.Rubble)
        {
            var flip = (c + r) % 2 != 0;
            var m = Matrix.CreateScale(T / 36.0, T / 36.0);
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
                    ctx.DrawGeometry(new SolidColorBrush(Color.Parse(fill)), new Pen(new SolidColorBrush(Color.Parse("#2a2119")), 1.5), g);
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

        if (ov.HasFlag(CellOverlay.Reach)) { Fill(Color.FromArgb(56, 95, 184, 207)); Edge(Color.FromArgb(115, 95, 184, 207)); }
        if (ov.HasFlag(CellOverlay.Dash)) { Fill(Color.FromArgb(46, 226, 184, 87)); Edge(Color.FromArgb(120, 226, 184, 87)); }
        if (ov.HasFlag(CellOverlay.Area)) { Fill(Color.FromArgb(87, 232, 131, 58)); Edge(Color.FromArgb(217, 232, 131, 58)); }
        if (ov.HasFlag(CellOverlay.AllyAura)) { Fill(Color.FromArgb(51, 127, 201, 160)); Edge(Color.FromArgb(128, 127, 201, 160)); }
        if (ov.HasFlag(CellOverlay.NoLos)) { Hatch(ctx, box, Color.FromArgb(128, 224, 96, 79)); Edge(Color.FromArgb(179, 224, 96, 79)); }
        if (ov.HasFlag(CellOverlay.EnemyAura)) { Hatch(ctx, box, Color.FromArgb(115, 224, 96, 79)); Edge(Color.FromArgb(179, 224, 96, 79)); }
    }

    /// <summary>The board's repeating 45° gradient: 3 px stripes every 8 px, restarting in each square.</summary>
    private static void Hatch(DrawingContext ctx, Rect box, Color colour)
    {
        var pen = new Pen(new SolidColorBrush(colour), 3);
        using (ctx.PushClip(box))
        {
            var step = 8 * Math.Sqrt(2);
            for (var n = -6; n < 12; n++)
            {
                var offset = step * n + 1.5 * Math.Sqrt(2); // y = x + T - offset
                var y0 = box.Height - offset;
                ctx.DrawLine(pen, new Point(box.X - 2, box.Y + y0 - 2), new Point(box.Right + 2, box.Y + y0 + box.Width + 2));
            }
        }
    }

    // -- doors -------------------------------------------------------------------------------------------------------

    private void DrawDoors(DrawingContext ctx, CombatGridState s, double T, double k)
    {
        bool IsDoor(int c, int r) => c >= 0 && r >= 0 && c < s.Columns && r < s.Rows && s.Terrain[c, r] == Terrain.Door;
        var jamb = new SolidColorBrush(Jamb);
        var j = 5 * k;
        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
            {
                if (s.Terrain[c, r] != Terrain.Door) continue;
                var box = new Rect(c * T, r * T, T, T);
                var entry = s.EntryDoors.Contains((c, r));
                ctx.DrawRectangle(new SolidColorBrush(entry ? EntryBg : DoorBg), null, box);
                var vertical = r == 0 || r == s.Rows - 1; // doors in the top and bottom walls run left to right
                if (vertical)
                {
                    if (!IsDoor(c - 1, r)) ctx.DrawRectangle(jamb, null, new Rect(box.X, box.Y, j, T));
                    if (!IsDoor(c + 1, r)) ctx.DrawRectangle(jamb, null, new Rect(box.Right - j, box.Y, j, T));
                }
                else
                {
                    if (!IsDoor(c, r - 1)) ctx.DrawRectangle(jamb, null, new Rect(box.X, box.Y, T, j));
                    if (!IsDoor(c, r + 1)) ctx.DrawRectangle(jamb, null, new Rect(box.X, box.Bottom - j, T, j));
                }
                if (entry)
                {
                    var g = new StreamGeometry();
                    using (var gc = g.Open())
                    {
                        gc.BeginFigure(new Point(box.X + 14 * k, box.Y + 14 * k), true);
                        gc.LineTo(new Point(box.X + 34 * k, box.Y + 24 * k));
                        gc.LineTo(new Point(box.X + 14 * k, box.Y + 34 * k));
                        gc.EndFigure(true);
                    }
                    ctx.DrawGeometry(new SolidColorBrush(Ember), null, g);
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
        ctx.DrawRectangle(new SolidColorBrush(bg), null, new Rect(at.X, at.Y, w, h), 4, 4);
        ctx.DrawText(f, new Point(at.X + (w - f.Width) / 2, at.Y + (h - f.Height) / 2));
    }

    private void DrawAttack(DrawingContext ctx, AttackPreview a, double T, double k)
    {
        var side = a.BurstSize * T;
        var burst = new Rect((a.BurstCol - a.BurstSize / 2) * T, (a.BurstRow - a.BurstSize / 2) * T, side, side);
        if (a.BurstSize > 0) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Ember), 2, new DashStyle([4, 4], 0)), burst);
        var dash = new Pen(new SolidColorBrush(Text), Math.Max(2, 3 * k), new DashStyle([8.0 / 3, 6.0 / 3], 0), PenLineCap.Round);
        ctx.DrawLine(dash, Center(a.FromCol, a.FromRow, T), Center(a.ToCol, a.ToRow, T));
        if (!string.IsNullOrEmpty(a.HitChance)) DrawChip(ctx, a.HitChance, new Point((a.FromCol + 3) * T - 4 * k, (a.FromRow) * T - 26 * k), Ember, Dark, 48, k);
        if (!string.IsNullOrEmpty(a.NoLosText)) DrawChip(ctx, a.NoLosText, new Point(a.NoLosCol * T - 4 * k, a.NoLosRow * T + 4 * k), Red, Dark, 56, k);
    }

    private static Point Center(int c, int r, double T) => new(c * T + T / 2, r * T + T / 2);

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
        var x = u.Col * T + 5 * k;
        var y = u.Row * T + 8 * k;
        var w = 38 * k;
        // HP bar above the token.
        var barH = Math.Max(3, 4 * k);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#3a332a")), null, new Rect(x, u.Row * T + 2 * k, w, barH));
        var hp = u.HpFraction > 0.5 ? "#e2b857" : u.HpFraction > 0.25 ? "#e8833a" : "#e0604f";
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(hp)), null, new Rect(x, u.Row * T + 2 * k, w * Math.Clamp(u.HpFraction, 0, 1), barH));

        var border = Math.Max(2, 3 * k);
        var token = new Rect(x + border / 2, y + border / 2, w - border, w - border);
        if (u.Side == UnitSide.Hero)
        {
            var tint = Color.Parse(u.Tint);
            ctx.DrawRectangle(new SolidColorBrush(tint), new Pen(new SolidColorBrush(u.IsActive ? Text : tint), border), token, 10 * k, 10 * k);
            DrawCentered(ctx, u.Letter, Math.Max(11, 19 * k), Dark, new Rect(x, y, w, w));
        }
        else
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#8c2f26")), new Pen(new SolidColorBrush(Text), border), token, 10 * k, 10 * k);
            var icon = 22 * k;
            var ik = icon / 24;
            using (ctx.PushTransform(Matrix.CreateScale(ik, ik) * Matrix.CreateTranslation(x + (w - icon) / 2, y + (w - icon) / 2)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Text), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Skull);
        }
    }
}
