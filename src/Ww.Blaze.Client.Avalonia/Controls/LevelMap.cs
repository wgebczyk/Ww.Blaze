using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// Where the level map is looking (board P2Level): the point of the map at the middle of the view and the zoom. The map is drawn on the board's own scale, 196 units between neighbouring tiles; a room is a
/// 12 by 12 floor plan of 12 unit tiles inside a 7.2 unit wall, a hall a 6 by 6 one. The floor layer and the label layer both read this.
/// </summary>
public sealed class LevelView
{
    public const double Pitch = 196, RoomBox = 158.4, HallBox = 86.4, TileSize = 12, Ring = 7.2;
    public const double MinZoom = 0.35, MaxZoom = 1.6;

    public DungeonMapState? State { get; set; }
    public Point Focus { get; set; }
    public double Zoom { get; set; } = 1;
    public Size Size { get; set; }

    public static Point CentreOf(MapRoom r) => new((r.Col + 0.5) * Pitch, (r.Row + 0.5) * Pitch);
    public static double BoxOf(MapRoom r) => r.Kind == RoomKind.Hall ? HallBox : RoomBox;
    public static Rect BoxRect(MapRoom r) { var c = CentreOf(r); var b = BoxOf(r); return new Rect(c.X - b / 2, c.Y - b / 2, b, b); }

    public Matrix ToScreen => Matrix.CreateTranslation(-Focus.X, -Focus.Y) * Matrix.CreateScale(Zoom, Zoom) * Matrix.CreateTranslation(Size.Width / 2, Size.Height / 2);
    public Point ToMap(Point screen) => new((screen.X - Size.Width / 2) / Zoom + Focus.X, (screen.Y - Size.Height / 2) / Zoom + Focus.Y);
    public Rect ToScreenRect(Rect map) => map.TransformToAABB(ToScreen);

    public MapRoom? PartyRoom => State?.Rooms.FirstOrDefault(r => r.HasParty);

    /// <summary>The room whose tile holds a map point (the whole 196 unit cell, so a click near a room still finds it).</summary>
    public MapRoom? RoomAt(Point map)
    {
        if (State is not { } s) return null;
        int col = (int)Math.Floor(map.X / Pitch), row = (int)Math.Floor(map.Y / Pitch);
        return s.Rooms.FirstOrDefault(r => r.Col == col && r.Row == row);
    }

    /// <summary>The range the focus may take: the map's extent, a cell more on every side.</summary>
    public Rect FocusLimits()
    {
        if (State is not { Rooms.Count: > 0 } s) return new Rect(0, 0, 0, 0);
        double x0 = s.Rooms.Min(r => r.Col) * Pitch, x1 = (s.Rooms.Max(r => r.Col) + 1) * Pitch, y0 = s.Rooms.Min(r => r.Row) * Pitch, y1 = (s.Rooms.Max(r => r.Row) + 1) * Pitch;
        return new Rect(x0 - Pitch / 2, y0 - Pitch / 2, x1 - x0 + Pitch, y1 - y0 + Pitch);
    }

    public void ClampFocus()
    {
        var l = FocusLimits();
        Focus = new Point(Math.Clamp(Focus.X, l.Left, Math.Max(l.Left, l.Right)), Math.Clamp(Focus.Y, l.Top, Math.Max(l.Top, l.Bottom)));
    }

    public void CentreOnParty()
    {
        var r = PartyRoom ?? State?.Rooms.FirstOrDefault();
        if (r is not null) Focus = CentreOf(r);
    }
}

/// <summary>The floor layer of the level map: corridors, then the rooms and halls as small floor plans, "?" tiles for what is not known yet, a gilt dashed frame round a room the party may walk into.</summary>
public sealed class BzLevelMap : Control
{
    private static readonly Color Ink = Palette.Ink, Floor = Palette.FloorPaper, Rubble = Palette.Rubble, Wall = Palette.WallTop, Ledge = Palette.Ledge,
        Gilt = Palette.Gilt, Faint = Palette.InkFaint, Vellum = Palette.PaperDeep;

    private readonly LevelView _view;
    private readonly Dictionary<string, Plan> _plans = [];
    private static readonly IBrush WallHatch = MakeHatch();
    private static readonly IBrush FogHatch = MakeFog();

    public BzLevelMap(LevelView view) { _view = view; IsHitTestVisible = false; ClipToBounds = true; }

    public void Refresh() => InvalidateVisual();

    // -- the plans ------------------------------------------------------------------------------------------------------------------

    private enum Side { W, E, N, S }
    private sealed class Plan { public int N; public byte[,] T = new byte[0, 0]; public List<(Side Side, int Tile)> Doors = []; public List<(double X, double Y, double R)> Stones = []; public char[,]? G; public int DoorWidth = 2; }   // T: 0 floor, 1 wall, 2 rubble

    private static int Hash(string s) { unchecked { int h = 17; foreach (var c in s) h = h * 31 + c; return h; } }

    private Plan PlanFor(MapRoom room, DungeonMapState s)
    {
        if (room.Look is { } look) return LookPlan(room, look, s);
        if (_plans.TryGetValue(room.Id, out var cached) && cached.N == (room.Kind == RoomKind.Hall ? 6 : 12) && cached.G is null) return cached;
        bool hall = room.Kind == RoomKind.Hall;
        int n = hall ? 6 : 12;
        var p = new Plan { N = n, T = new byte[n, n] };
        for (int c = 0; c < n; c++) for (int r = 0; r < n; r++) p.T[c, r] = (byte)(c == 0 || r == 0 || c == n - 1 || r == n - 1 ? 1 : 0);
        var reserved = new HashSet<(int, int)>();
        foreach (var l in s.Links)
        {
            var other = l.A == room.Id ? l.B : l.B == room.Id ? l.A : null;
            if (other is null || s.Find(other) is not { } o) continue;
            int dc = o.Col - room.Col, dr = o.Row - room.Row;
            int t = hall ? 2 : (int)Math.Clamp(l.Offset, 0, 8) + 1;
            Side side = dc > 0 ? Side.E : dc < 0 ? Side.W : dr > 0 ? Side.S : Side.N;
            p.Doors.Add((side, t));
            for (int k = 0; k < 2; k++)
            {
                int a = t + k;
                var (c, r) = side switch { Side.W => (0, a), Side.E => (n - 1, a), Side.N => (a, 0), _ => (a, n - 1) };
                p.T[c, r] = 0;
                for (int d = 1; d <= 3; d++)   // a lane three tiles deep stays clear in front of the door
                    reserved.Add(side switch { Side.W => (d, a), Side.E => (n - 1 - d, a), Side.N => (a, d), _ => (a, n - 1 - d) });
            }
        }
        var rng = new Random(Hash(room.Id));
        if (!hall)
        {
            if (room.Kind == RoomKind.Boss)
                foreach (var (c, r) in new[] { (3, 3), (8, 3), (3, 8), (8, 8) }) { p.T[c, r] = 1; if (c + 1 < n) p.T[c + 1, r] = 1; p.T[c, r + 1] = 1; p.T[c + 1, r + 1] = 1; }
            else if (room.Kind != RoomKind.Start)
                for (int i = 0, tries = 0; i < 3 && tries < 30; tries++)
                {
                    int w = 1 + rng.Next(3), h = 1 + rng.Next(2), c0 = 2 + rng.Next(8 - w), r0 = 2 + rng.Next(8 - h);
                    bool free = true;
                    for (int c = c0 - 1; c <= c0 + w; c++) for (int r = r0 - 1; r <= r0 + h; r++) if (reserved.Contains((c, r)) || (c >= 0 && c < n && r >= 0 && r < n && p.T[c, r] == 1 && c > 0 && r > 0 && c < n - 1 && r < n - 1)) free = false;
                    if (!free) continue;
                    for (int c = c0; c < c0 + w; c++) for (int r = r0; r < r0 + h; r++) p.T[c, r] = 1;
                    i++;
                }
            for (int patch = 0; patch < 2; patch++)
            {
                int c = 2 + rng.Next(8), r = 2 + rng.Next(8);
                for (int k = 0, len = 2 + rng.Next(3); k < len; k++)
                {
                    if (p.T[c, r] == 0 && !reserved.Contains((c, r))) { p.T[c, r] = 2; p.Stones.Add((c, r, 0)); }
                    c = Math.Clamp(c + rng.Next(3) - 1, 1, n - 2); r = Math.Clamp(r + rng.Next(3) - 1, 1, n - 2);
                }
            }
        }
        _plans[room.Id] = p;
        return p;
    }

    /// <summary>The plan of an authored room: its own squares (16 by 16, no wall ring in the grid), doors four squares wide in the middle of each side that has a corridor.</summary>
    private Plan LookPlan(MapRoom room, MapLook look, DungeonMapState s)
    {
        if (_plans.TryGetValue(room.Id, out var cached) && cached.G is not null) return cached;
        int n = look.Rows.Count;
        var p = new Plan { N = n, T = new byte[n, n], G = new char[n, n], DoorWidth = 4 };
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                char ch = look.Rows[r][c];
                p.G[c, r] = ch;
                p.T[c, r] = look.Tiles.GetValueOrDefault(ch, '.') switch { 'w' => (byte)1, 'r' => (byte)2, _ => (byte)0 };
            }
        foreach (var l in s.Links)
        {
            var other = l.A == room.Id ? l.B : l.B == room.Id ? l.A : null;
            if (other is null || s.Find(other) is not { } o) continue;
            int dc = o.Col - room.Col, dr = o.Row - room.Row;
            p.Doors.Add((dc > 0 ? Side.E : dc < 0 ? Side.W : dr > 0 ? Side.S : Side.N, (n - 4) / 2));
        }
        _plans[room.Id] = p;
        return p;
    }

    // -- drawing --------------------------------------------------------------------------------------------------------------------

    private static IBrush MakeHatch()
    {
        var tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing { Brush = new SolidColorBrush(Wall), Geometry = new RectangleGeometry(new Rect(0, 0, 4, 4)) });
        tile.Children.Add(new GeometryDrawing { Pen = new Pen(new SolidColorBrush(Ink), 1), Geometry = new LineGeometry(new Point(0.5, 0), new Point(0.5, 4)) });
        return new DrawingBrush { Drawing = tile, TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 4, 4, RelativeUnit.Absolute), SourceRect = new RelativeRect(0, 0, 4, 4, RelativeUnit.Absolute), Transform = new RotateTransform(45) };
    }

    private static IBrush MakeFog()
    {
        var tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing { Pen = new Pen(new SolidColorBrush(Ink, 0.22), 0.8), Geometry = new LineGeometry(new Point(0.4, 0), new Point(0.4, 12)) });
        return new DrawingBrush { Drawing = tile, TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 12, 12, RelativeUnit.Absolute), SourceRect = new RelativeRect(0, 0, 12, 12, RelativeUnit.Absolute), Transform = new RotateTransform(-30) };
    }

    public override void Render(DrawingContext ctx)
    {
        if (_view.State is not { } s) return;
        _view.Size = Bounds.Size;
        ctx.DrawRectangle(new SolidColorBrush(Palette.Room), null, new Rect(Bounds.Size));
        using var _ = ctx.PushTransform(_view.ToScreen);
        var visible = new Rect(_view.ToMap(default), _view.ToMap(new Point(Bounds.Width, Bounds.Height))).Inflate(LevelView.RoomBox);

        foreach (var l in s.Links) DrawCorridor(ctx, s, l);
        foreach (var room in s.Rooms)
        {
            if (!visible.Intersects(LevelView.BoxRect(room))) continue;
            if (room.Visibility == RoomVisibility.Seen) DrawUnknown(ctx, room);
            else DrawRoom(ctx, s, room);
        }
        foreach (var room in s.Rooms.Where(r => r.CanEnter && visible.Intersects(LevelView.BoxRect(r))))
        {
            var box = LevelView.BoxRect(room).Inflate(8);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Gilt), 2.4, new DashStyle([2.5, 1.5], 0)), box);
        }
    }

    /// <summary>The door a corridor leaves a room by, and the map point on the room's edge it starts from.</summary>
    private static Point DoorPoint(MapRoom a, MapRoom b, double offset)
    {
        var c = LevelView.CentreOf(a);
        double half = LevelView.BoxOf(a) / 2 - LevelView.Ring;
        double shift = a.Kind == RoomKind.Hall ? 0 : (offset - 4) * LevelView.TileSize;
        int dc = b.Col - a.Col, dr = b.Row - a.Row;
        return dc != 0 ? new Point(c.X + Math.Sign(dc) * half, c.Y + shift) : new Point(c.X + shift, c.Y + Math.Sign(dr) * half);
    }

    private static void DrawCorridor(DrawingContext ctx, DungeonMapState s, MapLink l)
    {
        if (s.Find(l.A) is not { } a || s.Find(l.B) is not { } b) return;
        var p = DoorPoint(a, b, l.Offset);
        var q = DoorPoint(b, a, l.Offset);
        bool horizontal = a.Row == b.Row;
        var mid = horizontal ? new Point((p.X + q.X) / 2, 0) : new Point(0, (p.Y + q.Y) / 2);
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(p, false);
            if (horizontal) { c.LineTo(new Point(mid.X, p.Y)); c.LineTo(new Point(mid.X, q.Y)); }
            else { c.LineTo(new Point(p.X, mid.Y)); c.LineTo(new Point(q.X, mid.Y)); }
            c.LineTo(q);
            c.EndFigure(false);
        }
        bool known = a.Visibility != RoomVisibility.Seen && b.Visibility != RoomVisibility.Seen;
        if (known)
        {
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Ink), 39, lineJoin: PenLineJoin.Miter), g);
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Floor), 36, lineJoin: PenLineJoin.Miter), g);
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Ink, 0.12), 36, new DashStyle([1.0 / 36, 11.0 / 36], 0), lineJoin: PenLineJoin.Miter), g);
        }
        else
        {
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Faint), 39, new DashStyle([6.0 / 39, 5.0 / 39], 0)), g);
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Vellum), 36), g);
        }
    }

    private static void DrawUnknown(DrawingContext ctx, MapRoom room)
    {
        double size = room.Kind == RoomKind.Hall ? 70 : 144;
        var c = LevelView.CentreOf(room);
        var box = new Rect(c.X - size / 2, c.Y - size / 2, size, size);
        ctx.DrawRectangle(new SolidColorBrush(Vellum), new Pen(new SolidColorBrush(Faint), 1.5, new DashStyle([6 / 1.5, 4 / 1.5], 0)), box);
        ctx.DrawRectangle(FogHatch, null, box);
        var q = Text("?", 38, Palette.InkSoft, true, title: false);
        ctx.DrawText(q, new Point(c.X - q.Width / 2, c.Y - q.Height / 2));
    }

    private void DrawRoom(DrawingContext ctx, DungeonMapState s, MapRoom room)
    {
        var plan = PlanFor(room, s);
        var box = LevelView.BoxRect(room);
        var dim = room.Visibility == RoomVisibility.Revealed;
        using var _ = dim ? ctx.PushOpacity(0.6) : default;
        ctx.DrawRectangle(WallHatch, new Pen(new SolidColorBrush(Ink), 1.2), box);
        int n = plan.N;
        double x0 = box.X + LevelView.Ring, y0 = box.Y + LevelView.Ring, t = (box.Width - 2 * LevelView.Ring) / n;
        var floor = new SolidColorBrush(Floor);
        var rubble = new SolidColorBrush(Rubble);
        var ledge = new SolidColorBrush(Ledge);
        var line = new Pen(new SolidColorBrush(Ink, 0.2), 0.5);
        var edge = new Pen(new SolidColorBrush(Ink), 0.8);
        for (int c = 0; c < n; c++)
            for (int r = 0; r < n; r++)
            {
                var tile = new Rect(x0 + c * t, y0 + r * t, t, t);
                byte k = plan.T[c, r];
                if (plan.G is not null) { DrawSquare(ctx, tile, plan.G[c, r], k, floor, line); continue; }
                if (k == 1)
                {
                    // a wall tile with floor below it shows its face: a darker strip and an ink line
                    if (r + 1 < n && plan.T[c, r + 1] != 1)
                    {
                        ctx.DrawRectangle(ledge, null, new Rect(tile.X, tile.Bottom - 2.5, t, 2.5));
                        ctx.DrawLine(edge, new Point(tile.X, tile.Bottom - 2.5), new Point(tile.Right, tile.Bottom - 2.5));
                    }
                    continue;
                }
                ctx.DrawRectangle(k == 2 ? rubble : floor, null, tile);
                ctx.DrawRectangle(null, line, tile);
            }
        foreach (var (c, r, _) in plan.Stones)
        {
            var cx = x0 + (c + 0.5) * t; var cy = y0 + (r + 0.5) * t;
            ctx.DrawEllipse(new SolidColorBrush(Palette.Pebble), new Pen(new SolidColorBrush(Ink), 0.8), new Point(cx - 2, cy - 1), 2.2, 2.2);
            ctx.DrawEllipse(new SolidColorBrush(Palette.Pebble), new Pen(new SolidColorBrush(Ink), 0.8), new Point(cx + 2.5, cy + 2), 1.4, 1.4);
        }
        // doors: gilt dashes across the opening, on the wall's outer edge
        var dash = new Pen(new SolidColorBrush(Gilt), 2.4, new DashStyle([4 / 2.4, 2 / 2.4], 0));
        foreach (var (side, tile) in plan.Doors)
            for (int k = 0; k < plan.DoorWidth; k++)
            {
                double a = tile + k;
                var (p1, p2) = side switch
                {
                    Side.W => (new Point(x0 + 0.5, y0 + a * t + 1), new Point(x0 + 0.5, y0 + (a + 1) * t - 1)),
                    Side.E => (new Point(x0 + n * t - 0.5, y0 + a * t + 1), new Point(x0 + n * t - 0.5, y0 + (a + 1) * t - 1)),
                    Side.N => (new Point(x0 + a * t + 1, y0 + 0.5), new Point(x0 + (a + 1) * t - 1, y0 + 0.5)),
                    _ => (new Point(x0 + a * t + 1, y0 + n * t - 0.5), new Point(x0 + (a + 1) * t - 1, y0 + n * t - 0.5)),
                };
                ctx.DrawLine(dash, p1, p2);
            }

        // an authored room keeps its middle free: the badge is small and sits on the corner of the wall
        if (room.Kind != RoomKind.Hall) { if (room.Look is null) DrawMedallion(ctx, room, box.Center); else DrawMedallion(ctx, room, new Point(box.X + 5, box.Y + 5), 0.5); }
        if (room.Cleared && room.Visibility == RoomVisibility.Visited && room.Kind != RoomKind.Hall) DrawCheck(ctx, new Point(box.Right - 2, box.Y + 2));
        if (room.HasParty)
        {
            var b = box.Inflate(9);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Gilt, 0.2), 6), box.Inflate(13));
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Gilt), 2), b);
        }
    }

    /// <summary>One square of an authored room. The characters are the Cellar's (cellar.theme.json): C crate, B barrel, W wine rack, P pillar, # masonry, r stones, k coal, ~ water; any other character is drawn by its tile.</summary>
    private static void DrawSquare(DrawingContext ctx, Rect tile, char glyph, byte kind, IBrush floor, Pen line)
    {
        var ink = new Pen(new SolidColorBrush(Ink), 0.9);
        var c = tile.Center;
        double u = tile.Width;
        if (kind != 1)
        {
            ctx.DrawRectangle(floor, null, tile);
            if (kind == 2) ctx.DrawRectangle(glyph == '~' ? WaterTint : glyph == 'k' ? CoalTint : RubbleTint, null, tile);
            ctx.DrawRectangle(null, line, tile);
            if (glyph == 'r') { ctx.DrawEllipse(new SolidColorBrush(Palette.Pebble), ink, new Point(c.X - u * 0.15, c.Y - u * 0.1), u * 0.17, u * 0.17); ctx.DrawEllipse(new SolidColorBrush(Palette.Pebble), ink, new Point(c.X + u * 0.18, c.Y + u * 0.2), u * 0.11, u * 0.11); }
            else if (glyph == 'k') { ctx.DrawEllipse(CoalBrush, null, new Point(c.X - u * 0.2, c.Y - u * 0.15), u * 0.2, u * 0.2); ctx.DrawEllipse(CoalBrush, null, new Point(c.X + u * 0.18, c.Y + u * 0.15), u * 0.15, u * 0.15); }
            else if (glyph == '~') ctx.DrawLine(new Pen(new SolidColorBrush(Palette.Ink, 0.45), 0.8), new Point(tile.X + u * 0.2, c.Y), new Point(tile.Right - u * 0.2, c.Y));
            return;
        }
        ctx.DrawRectangle(new SolidColorBrush(Floor), null, tile);
        switch (glyph)
        {
            case 'C':
                var crate = tile.Deflate(u * 0.08);
                ctx.DrawRectangle(new SolidColorBrush(Palette.Ledge), ink, crate);
                ctx.DrawLine(ink, crate.TopLeft, crate.BottomRight); ctx.DrawLine(ink, crate.TopRight, crate.BottomLeft);
                break;
            case 'B':
                ctx.DrawEllipse(new SolidColorBrush(Palette.Ledge), ink, c, u * 0.42, u * 0.42);
                ctx.DrawEllipse(null, ink, c, u * 0.22, u * 0.22);
                break;
            case 'W':
                var rack = new Rect(tile.X + u * 0.1, tile.Y, u * 0.8, u);
                ctx.DrawRectangle(new SolidColorBrush(Palette.WallTop), ink, rack);
                ctx.DrawEllipse(new SolidColorBrush(Palette.Rubric), null, new Point(c.X, tile.Y + u * 0.3), u * 0.15, u * 0.15);
                ctx.DrawEllipse(new SolidColorBrush(Palette.Rubric), null, new Point(c.X, tile.Y + u * 0.7), u * 0.15, u * 0.15);
                break;
            case 'P':
                ctx.DrawEllipse(new SolidColorBrush(Palette.WallTop), new Pen(new SolidColorBrush(Ink), 1.2), c, u * 0.46, u * 0.46);
                ctx.DrawEllipse(null, ink, c, u * 0.26, u * 0.26);
                break;
            default:
                ctx.DrawRectangle(WallHatch, ink, tile.Deflate(0.4));
                break;
        }
    }

    private static readonly IBrush RubbleTint = new SolidColorBrush(Color.FromArgb(46, 90, 62, 30)), WaterTint = new SolidColorBrush(Color.FromArgb(66, 70, 110, 140)), CoalTint = new SolidColorBrush(Color.FromArgb(52, 43, 33, 24)), CoalBrush = new SolidColorBrush(Color.FromRgb(58, 46, 34));

    private static readonly Dictionary<RoomKind, Geometry> Icons = Enum.GetValues<RoomKind>().Where(k => k != RoomKind.Hall).ToDictionary(k => k, k => Geometry.Parse(BzDungeonMap.IconPathFor(k)));

    private static void DrawMedallion(DrawingContext ctx, MapRoom room, Point c, double scale = 1)
    {
        bool boss = room.Kind == RoomKind.Boss;
        var ink = new SolidColorBrush(boss ? Palette.Rubric : Ink);
        ctx.DrawEllipse(new SolidColorBrush(Palette.Paper), new Pen(ink, 1.6), c, 27 * scale, 27 * scale);
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Ink, 0.4), 0.8), c, 22.5 * scale, 22.5 * scale);
        double size = 30 * scale;
        using (ctx.PushOpacity(room.Cleared && !room.HasParty ? 0.6 : 1))
        using (ctx.PushTransform(Matrix.CreateScale(size / 24, size / 24) * Matrix.CreateTranslation(c.X - size / 2, c.Y - size / 2)))
            ctx.DrawGeometry(null, new Pen(ink, 1.9, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icons[room.Kind]);
    }

    private static void DrawCheck(DrawingContext ctx, Point c)
    {
        ctx.DrawEllipse(new SolidColorBrush(Palette.Verdigris), new Pen(new SolidColorBrush(Palette.Paper), 1.5), c, 9, 9);
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            gc.BeginFigure(new Point(c.X - 4, c.Y), false);
            gc.LineTo(new Point(c.X - 1.3, c.Y + 3));
            gc.LineTo(new Point(c.X + 3.7, c.Y - 3));
            gc.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Palette.Paper), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
    }

    internal static FormattedText Text(string text, double size, Color colour, bool bold, bool title = false, bool italic = false)
    {
        var family = Application.Current!.FindResource(title ? "BzTitleFont" : "BzBodyFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, italic ? FontStyle.Italic : FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size, new SolidColorBrush(colour));
    }
}

/// <summary>The label layer of the level map, above the shade: a paper chip under every room that is known (its name, what it is and whether it is cleared; gilt for the room the party is in).</summary>
public sealed class BzLevelLabels : Control
{
    private readonly LevelView _view;

    public BzLevelLabels(LevelView view) { _view = view; IsHitTestVisible = false; ClipToBounds = true; }

    public void Refresh() => InvalidateVisual();

    public static string NameOf(RoomKind k) => k switch
    {
        RoomKind.Start => "Stairs up", RoomKind.Easy => "Guard post", RoomKind.Normal => "Barracks", RoomKind.Hard => "Elite lair", RoomKind.Boss => "Boss room", _ => "Hall",
    };

    public static string WhatOf(RoomKind k) => k switch
    {
        RoomKind.Start => "start", RoomKind.Easy => "easy fight", RoomKind.Normal => "normal fight", RoomKind.Hard => "hard fight", RoomKind.Boss => "boss", _ => "hall",
    };

    public override void Render(DrawingContext ctx)
    {
        if (_view.State is not { } s) return;
        foreach (var room in s.Rooms)
        {
            if (room.Kind == RoomKind.Hall || room.Visibility == RoomVisibility.Seen) continue;
            var anchor = _view.ToScreen.Transform(new Point(LevelView.CentreOf(room).X, LevelView.BoxRect(room).Bottom + 12));
            string what = room.HasParty ? $"you are here · {WhatOf(room.Kind)}" : room.Cleared ? $"{WhatOf(room.Kind)} · cleared" : WhatOf(room.Kind);
            double z = Math.Clamp(_view.Zoom, 0.7, 1.3);
            var name = BzLevelMap.Text(room.Look?.Name ?? NameOf(room.Kind), 15 * z, Palette.Ink, true, title: true);
            var sub = BzLevelMap.Text(what, 12 * z, Palette.InkSoft, false, italic: true);
            double w = name.Width + 8 * z + sub.Width + 20 * z, h = Math.Max(name.Height, sub.Height) + 2 * z;
            var chip = new Rect(anchor.X - w / 2, anchor.Y - h / 2, w, h);
            if (room.HasParty)
            {
                ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Palette.GiltGlow, 0.5), 5), chip);
                ctx.DrawRectangle(new SolidColorBrush(Palette.Paper), new Pen(new SolidColorBrush(Palette.Gilt), 1.5), chip);
            }
            else ctx.DrawRectangle(new SolidColorBrush(Palette.Paper, 0.92), new Pen(new SolidColorBrush(Palette.Ink, 0.45), 1), chip);
            ctx.DrawText(name, new Point(chip.X + 10 * z, chip.Y + (h - name.Height) / 2));
            ctx.DrawText(sub, new Point(chip.X + 10 * z + name.Width + 8 * z, chip.Y + (h - sub.Height) / 2 + 1));
        }
    }
}
