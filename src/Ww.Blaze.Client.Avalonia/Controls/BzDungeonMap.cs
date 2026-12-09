using Avalonia.Layout;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The dungeon level map (DungeonMap, DungeonMapFull boards), drawn from a <see cref="DungeonMapState"/> on the board's 768 × 624 area:
/// 76 px tiles, halls as paths, rooms with an icon and name, "?" for unseen neighbours (fog on), dashed rooms never visited (fog off),
/// a check on cleared rooms, doors between rooms and the party marker on the current room.
/// </summary>
public class BzDungeonMap : Control
{
    public const double OriginX = 4, OriginY = 8;
    private double _pitch = 76, _box = 62, _ox = OriginX, _oy = OriginY;

    /// <summary>The distance between room centres: 113 px as drawn on the board, less when the map is wider or taller than the area (so a 10-column level still fits).</summary>
    private static double PitchFor(DungeonMapState s)
    {
        int cols = Math.Max(1, s.Rooms.Count == 0 ? 1 : s.Rooms.Max(r => r.Col) + 1), rows = Math.Max(1, s.Rooms.Count == 0 ? 1 : s.Rooms.Max(r => r.Row) + 1);
        return Math.Clamp(Math.Min(760.0 / cols, 600.0 / rows), 56, 113);
    }

    private static double BoxFor(double pitch) => Math.Min(78, pitch - 14);

    /// <summary>The pitch and the offset that centre the rooms in the 768 × 624 area.</summary>
    private static (double Pitch, double Ox, double Oy) LayoutFor(DungeonMapState s)
    {
        double pitch = PitchFor(s);
        int cols = s.Rooms.Count == 0 ? 1 : s.Rooms.Max(r => r.Col) + 1, rows = s.Rooms.Count == 0 ? 1 : s.Rooms.Max(r => r.Row) + 1;
        int minCol = s.Rooms.Count == 0 ? 0 : s.Rooms.Min(r => r.Col), minRow = s.Rooms.Count == 0 ? 0 : s.Rooms.Min(r => r.Row);
        double ox = OriginX + Math.Max(0, (760 - (cols - minCol) * pitch) / 2) - minCol * pitch;
        double oy = OriginY + Math.Max(0, (600 - (rows - minRow) * pitch) / 2) - minRow * pitch;
        return (pitch, ox, oy);
    }

    private Rect Cell(MapRoom room)
    {
        double x = _ox + room.Col * _pitch + (_pitch - _box) / 2, y = _oy + room.Row * _pitch + (_pitch - _box) / 2;
        return new Rect(x, y, _box, _box);
    }
    public static readonly StyledProperty<DungeonMapState?> StateProperty = AvaloniaProperty.Register<BzDungeonMap, DungeonMapState?>(nameof(State));

    static BzDungeonMap()
    {
        AffectsRender<BzDungeonMap>(StateProperty);
    }

    public DungeonMapState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }

    /// <summary>A room the party can walk into was clicked (live Dungeon screen); the argument is its id.</summary>
    public event Action<string>? RoomClicked;

    /// <summary>The room under a point of this control, or null.</summary>
    public MapRoom? RoomAt(Point p)
    {
        if (State is not { } s) return null;
        var (pitch, ox, oy) = LayoutFor(s);
        int col = (int)Math.Floor((p.X - ox) / pitch), row = (int)Math.Floor((p.Y - oy) / pitch);
        return s.Rooms.FirstOrDefault(r => r.Col == col && r.Row == row);
    }

    protected override void OnPointerPressed(global::Avalonia.Input.PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (RoomAt(e.GetPosition(this)) is { } room && room.Visibility != RoomVisibility.Revealed) { RoomClicked?.Invoke(room.Id); e.Handled = true; }
    }

    protected override void OnPointerMoved(global::Avalonia.Input.PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Cursor = RoomAt(e.GetPosition(this)) is { CanEnter: true } ? new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand) : null;
    }

    protected override Size MeasureOverride(Size available) => new(768, 624);

    private sealed record Look(string Bg, string Border, string Icon, string Path);

    // Parchment kit: rooms are paper squares ruled in ink; the kinds differ by icon (and rubric for the boss), not by fill.
    private static readonly Dictionary<RoomKind, Look> Looks = new()
    {
        [RoomKind.Start] = new(Palette.Hex.Paper, Palette.Hex.Ink, Palette.Hex.Ink, "M12 20 V5 M6 11 L12 5 L18 11"),
        [RoomKind.Easy] = new(Palette.Hex.Paper, Palette.Hex.Ink, Palette.Hex.Ink, "M6 21 V10 H8 V7 H10 V10 H14 V7 H16 V10 H18 V21 Z M10 21 V15 H14 V21"),
        [RoomKind.Normal] = new(Palette.Hex.Paper, Palette.Hex.Ink, Palette.Hex.Ink, "M4 4 V20 M20 4 V20 M4 9 H20 M4 15 H20 M7 9 V7 H11 V9 M7 15 V13 H11 V15"),
        [RoomKind.Hard] = new(Palette.Hex.Paper, Palette.Hex.Ink, Palette.Hex.Ink, "M6 4 L8 9 M18 4 L16 9 M7 10 C7 6 17 6 17 10 V14 L15 16 V20 H9 V16 L7 14 Z M10 12 L10.5 12 M14 12 L13.5 12"),
        [RoomKind.Boss] = new(Palette.Hex.Paper, Palette.Hex.Rubric, Palette.Hex.Rubric, "M4 18 L3 7 L8 11 L12 4 L16 11 L21 7 L20 18 Z M4 21 H20"),
        [RoomKind.Hall] = new(Palette.Hex.PaperDeep, Palette.Hex.InkFaint, Palette.Hex.InkSoft, "M3 12 H21 M12 3 V21 M9.5 12 a2.5 2.5 0 1 0 5 0 a2.5 2.5 0 1 0 -5 0"),   // a corridor junction
    };

    private static readonly Dictionary<RoomKind, Geometry> Icons = Looks.ToDictionary(k => k.Key, k => Geometry.Parse(k.Value.Path));

    public static string KindId(RoomKind k) => k.ToString().ToLowerInvariant();

    /// <summary>The icon path of a room kind (24 px grid), for the legend and the "you are here" medal.</summary>
    public static string IconPathFor(RoomKind k) => Looks[k].Path;

    /// <summary>The ink colour of a room kind (rubric for the boss).</summary>
    public static string InkFor(RoomKind k) => Looks[k].Icon;

    private static Color C(string hex) => Color.Parse(hex);
    private static IBrush B(string hex) => new SolidColorBrush(C(hex));

    private FormattedText Format(string text, double size, string colour, bool bold, double spacing = 0)
    {
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size, B(colour)) { };
    }

    public override void Render(DrawingContext ctx)
    {
        if (State is not { } s) return;
        (_pitch, _ox, _oy) = LayoutFor(s);
        _box = BoxFor(_pitch);
        // Faint column guides only (Parchment kit): the rooms and the lines between them carry the map.
        var guide = new Pen(new SolidColorBrush(C(Palette.Hex.Ink), 0.06), 1);
        int firstCol = s.Rooms.Count == 0 ? 0 : s.Rooms.Min(rm => rm.Col), lastCol = s.Rooms.Count == 0 ? 0 : s.Rooms.Max(rm => rm.Col) + 1;
        for (var c = firstCol; c <= lastCol; c++) ctx.DrawLine(guide, new Point(_ox + c * _pitch + 0.5, OriginY + 6), new Point(_ox + c * _pitch + 0.5, OriginY + 600));

        // Pointer hits land only on what is drawn (a corridor is a knot and some lines): a clear rectangle over each tile makes the whole tile, the one RoomAt answers for, clickable.
        foreach (var room in s.Rooms) ctx.DrawRectangle(Brushes.Transparent, null, new Rect(_ox + room.Col * _pitch, _oy + room.Row * _pitch, _pitch, _pitch));
        DrawLinks(ctx, s);
        foreach (var room in s.Rooms) DrawRoom(ctx, s, room);
        foreach (var room in s.Rooms.Where(r => r.CanEnter)) DrawEnterable(ctx, room);
        foreach (var room in s.Rooms.Where(r => r.HasParty)) DrawParty(ctx, room);
    }

    private void DrawRoom(DrawingContext ctx, DungeonMapState s, MapRoom room)
    {
        var box = Cell(room);
        if (room.Visibility == RoomVisibility.Seen)
        {
            ctx.DrawRectangle(B(Palette.Hex.PaperDeep), null, box.Deflate(3));
            ctx.DrawRectangle(null, new Pen(B(Palette.Hex.InkFaint), 1.5, new DashStyle([3.3, 2], 0)), box.Deflate(3.75));
            var q = Format("?", 26, Palette.Hex.InkSoft, true);
            ctx.DrawText(q, new Point(box.X + (box.Width - q.Width) / 2, box.Y + (box.Height - q.Height) / 2));
            return;
        }

        if (room.Kind == RoomKind.Hall)
        {
            // A junction: corridor ink to each neighbour and a small paper knot in the middle.
            var visited = room.Visibility == RoomVisibility.Visited;
            var pen = new Pen(new SolidColorBrush(C(Palette.Hex.Ink), 0.75), 2, visited ? null : new DashStyle([2, 2], 0));
            var centre = box.Center;
            var ends = new List<Point>();
            foreach (var l in s.Links)
            {
                var other = l.A == room.Id ? l.B : l.B == room.Id ? l.A : null;
                if (other is null || s.Find(other) is not { } o) continue;
                var dc = o.Col - room.Col; var dr = o.Row - room.Row;
                ends.Add(new Point(centre.X + dc * _pitch / 2, centre.Y + dr * _pitch / 2));
            }
            foreach (var e in ends) ctx.DrawLine(pen, centre, e);
            ctx.DrawEllipse(B(visited ? Palette.Hex.Paper : Palette.Hex.PaperDeep), new Pen(B(Palette.Hex.Ink), 1.5), centre, 7, 7);
            return;
        }

        var look = Looks[room.Kind];
        var boss = room.Kind == RoomKind.Boss;
        string bg = look.Bg, border = look.Border, icon = look.Icon;
        var dashed = false;
        var inner = box.Deflate(3);
        if (room.Visibility == RoomVisibility.Revealed) { bg = Palette.Hex.PaperDeep; border = Palette.Hex.InkFaint; icon = Palette.Hex.InkSoft; dashed = true; }
        else if (room.Cleared) { icon = Palette.Hex.Ink; }
        ctx.DrawRectangle(B(bg), null, inner);
        ctx.DrawRectangle(null, new Pen(B(border), 1.5, dashed ? new DashStyle([3.3, 2], 0) : null), inner.Deflate(0.75));
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(C(Palette.Hex.Ink), 0.45), 1), inner.Deflate(3.5));

        double iconSize = box.Width * 0.5;
        using (ctx.PushOpacity(room.Cleared && room.Visibility == RoomVisibility.Visited ? 0.45 : 1))
        using (ctx.PushTransform(Matrix.CreateScale(iconSize / 24.0, iconSize / 24.0) * Matrix.CreateTranslation(box.X + (box.Width - iconSize) / 2, box.Y + (box.Height - iconSize) / 2)))
            ctx.DrawGeometry(null, new Pen(B(icon), 1.9 * 24 / iconSize * 1.0 + 0.4, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icons[room.Kind]);
        if (room.Cleared && room.Visibility == RoomVisibility.Visited)
        {
            var badge = new Rect(box.Right - 4 - 18, box.Y + 4, 18, 18);
            ctx.DrawEllipse(B(Palette.Hex.Verdigris), new Pen(B(Palette.Hex.Paper), 1.5), badge.Center, 9, 9);
            var g = new StreamGeometry();
            using (var gc = g.Open())
            {
                gc.BeginFigure(new Point(badge.X + 18 * 4.5 / 16, badge.Y + 18 * 8.5 / 16), false);
                gc.LineTo(new Point(badge.X + 18 * 7 / 16, badge.Y + 18 * 11 / 16));
                gc.LineTo(new Point(badge.X + 18 * 11.5 / 16, badge.Y + 18 * 5.5 / 16));
                gc.EndFigure(false);
            }
            ctx.DrawGeometry(null, new Pen(B(Palette.Hex.Paper), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
        }
    }

    /// <summary>The lines between rooms, centre to centre under the boxes: solid ink between two visited rooms, dashed and muted toward what has not been visited. Junctions draw their own halves.</summary>
    private void DrawLinks(DrawingContext ctx, DungeonMapState s)
    {
        foreach (var l in s.Links)
        {
            if (s.Find(l.A) is not { } a || s.Find(l.B) is not { } b) continue;
            if (a.Kind == RoomKind.Hall && b.Kind == RoomKind.Hall) continue;
            var both = a.Visibility == RoomVisibility.Visited && b.Visibility == RoomVisibility.Visited;
            var pen = new Pen(B(both ? Palette.Hex.Ink : Palette.Hex.InkFaint), 2, both ? null : new DashStyle([2.5, 2], 0));
            ctx.DrawLine(pen, Cell(a).Center, Cell(b).Center);
        }
    }

    /// <summary>A room the party can walk into now: a dashed gilt frame, so the player sees where a click works.</summary>
    private void DrawEnterable(DrawingContext ctx, MapRoom room)
    {
        var box = Cell(room);
        ctx.DrawRectangle(null, new Pen(B(Palette.Hex.Gilt), 2, new DashStyle([2.5, 1.5], 0)), box.Inflate(2));
    }

    private void DrawParty(DrawingContext ctx, MapRoom room)
    {
        var box = Cell(room);
        // You are here: a gilt double rule round the room (the board's Current look) and the four hero tokens along its foot.
        ctx.DrawRectangle(null, new Pen(B(Palette.Hex.Gilt), 2.5), box.Inflate(3));
        var tints = new[] { Palette.Hex.Gilt, Palette.Hex.Lapis, Palette.Hex.Verdigris, Palette.Hex.Umber };
        var x = box.X + (box.Width - (4 * 14 + 3 * 3)) / 2;
        foreach (var t in tints)
        {
            ctx.DrawRectangle(B(t), new Pen(B(Palette.Hex.Ink), 1), new Rect(x + 0.5, box.Bottom - 6 - 14 + 0.5, 13, 13), 3, 3);
            x += 17;
        }
    }
}

/// <summary>The map with its heading and foot note, in the board's 800 × 772 panel (Clean look, D4).</summary>
public sealed class BzDungeonMapPanel : UserControl
{
    public BzDungeonMapPanel(MapPanelModel m)
    {
        Width = 800; Height = 772;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(new TextBlock { Text = m.Title, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, FontWeight = FontWeight.Bold, FontSize = 23, LineHeight = 28 });
        head.Children.Add(CardUi.Place(new TextBlock { Text = $"{(m.Seed.Length > 0 ? $"Seed {m.Seed}, " : "")}{(m.Map.FogOn ? "fog of war on" : "fog of war off")}", FontSize = 15, LineHeight = 20, Foreground = ShellRes.Brush("InkSoft"), VerticalAlignment = VerticalAlignment.Bottom }, 1));
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), RowSpacing = 12, Margin = new Thickness(16) };
        grid.Children.Add(head);
        var map = new BzDungeonMap { State = m.Map, HorizontalAlignment = HorizontalAlignment.Left };
        Grid.SetRow(map, 1);
        grid.Children.Add(map);
        var foot = new TextBlock { Text = m.FootNote, FontSize = 15, LineHeight = 20, Foreground = ShellRes.Brush("InkSoft"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetRow(foot, 2);
        grid.Children.Add(foot);
        Content = grid;
        Map = map;
    }

    public BzDungeonMap Map { get; }
}
