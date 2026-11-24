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
    public const double Tile = 76, OriginX = 4, OriginY = 8;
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
        int col = (int)Math.Floor((p.X - OriginX) / Tile), row = (int)Math.Floor((p.Y - OriginY) / Tile);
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
        [RoomKind.Start] = new("#efe3c6", "#2b2118", "#2b2118", "M12 20 V5 M6 11 L12 5 L18 11"),
        [RoomKind.Easy] = new("#efe3c6", "#2b2118", "#2b2118", "M6 21 V10 H8 V7 H10 V10 H14 V7 H16 V10 H18 V21 Z M10 21 V15 H14 V21"),
        [RoomKind.Normal] = new("#efe3c6", "#2b2118", "#2b2118", "M4 4 V20 M20 4 V20 M4 9 H20 M4 15 H20 M7 9 V7 H11 V9 M7 15 V13 H11 V15"),
        [RoomKind.Hard] = new("#efe3c6", "#2b2118", "#2b2118", "M6 4 L8 9 M18 4 L16 9 M7 10 C7 6 17 6 17 10 V14 L15 16 V20 H9 V16 L7 14 Z M10 12 L10.5 12 M14 12 L13.5 12"),
        [RoomKind.Boss] = new("#efe3c6", "#9e2a1f", "#9e2a1f", "M4 18 L3 7 L8 11 L12 4 L16 11 L21 7 L20 18 Z M4 21 H20"),
    };

    private static readonly Dictionary<RoomKind, Geometry> Icons = Looks.ToDictionary(k => k.Key, k => Geometry.Parse(k.Value.Path));

    public static string KindId(RoomKind k) => k.ToString().ToLowerInvariant();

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
        ctx.DrawRectangle(B("#ece0c0"), new Pen(B("#2b2118"), 1), new Rect(0.5, 0.5, 767, 623));
        // Faint grid of tiles.
        var gridPen = new Pen(new SolidColorBrush(C("#2b2118"), 0.07), 1);
        for (var c = 0; c <= 10; c++) ctx.DrawLine(gridPen, new Point(OriginX + c * Tile + 0.5, OriginY), new Point(OriginX + c * Tile + 0.5, OriginY + 608));
        for (var r = 0; r <= 8; r++) ctx.DrawLine(gridPen, new Point(OriginX, OriginY + r * Tile + 0.5), new Point(OriginX + 760, OriginY + r * Tile + 0.5));

        foreach (var room in s.Rooms) DrawRoom(ctx, s, room);
        DrawDoors(ctx, s);
        foreach (var room in s.Rooms.Where(r => r.CanEnter)) DrawEnterable(ctx, room);
        foreach (var room in s.Rooms.Where(r => r.HasParty)) DrawParty(ctx, room);
    }

    private void DrawRoom(DrawingContext ctx, DungeonMapState s, MapRoom room)
    {
        var box = new Rect(OriginX + room.Col * Tile, OriginY + room.Row * Tile, Tile, Tile);
        if (room.Visibility == RoomVisibility.Seen)
        {
            ctx.DrawRectangle(B("#e4d3ab"), null, box.Deflate(3));
            ctx.DrawRectangle(null, new Pen(B("#8a7b63"), 1.5, new DashStyle([3.3, 2], 0)), box.Deflate(3.75));
            var q = Format("?", 26, "#5a4a38", true);
            ctx.DrawText(q, new Point(box.X + (box.Width - q.Width) / 2, box.Y + (box.Height - q.Height) / 2));
            return;
        }

        if (room.Kind == RoomKind.Hall)
        {
            // A junction: corridor ink to each neighbour and a small paper knot in the middle.
            var visited = room.Visibility == RoomVisibility.Visited;
            var pen = new Pen(new SolidColorBrush(C("#2b2118"), 0.75), 2, visited ? null : new DashStyle([2, 2], 0));
            var centre = new Point(box.X + 38, box.Y + 38);
            var ends = new List<Point>();
            foreach (var l in s.Links)
            {
                var other = l.A == room.Id ? l.B : l.B == room.Id ? l.A : null;
                if (other is null || s.Find(other) is not { } o) continue;
                var dc = o.Col - room.Col; var dr = o.Row - room.Row;
                ends.Add(new Point(box.X + 38 + dc * 38, box.Y + 38 + dr * 38));
            }
            foreach (var e in ends) ctx.DrawLine(pen, centre, e);
            ctx.DrawEllipse(B(visited ? "#efe3c6" : "#e4d3ab"), new Pen(B("#2b2118"), 1.5), centre, 7, 7);
            return;
        }

        var look = Looks[room.Kind];
        var boss = room.Kind == RoomKind.Boss;
                string bg = look.Bg, border = look.Border, icon = look.Icon, label = "#2b2118";
        var dashed = false;
        var inner = box.Deflate(3);
        if (room.Visibility == RoomVisibility.Revealed) { bg = "#e4d3ab"; border = "#8a7b63"; icon = "#5a4a38"; dashed = true; label = "#5a4a38"; }
        else if (room.Cleared) { icon = "#2b2118"; label = "#8a7b63"; }
        ctx.DrawRectangle(B(bg), null, inner);
        ctx.DrawRectangle(null, new Pen(B(border), 1.5, dashed ? new DashStyle([3.3, 2], 0) : null), inner.Deflate(0.75));
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(C("#2b2118"), 0.45), 1), inner.Deflate(3.5));

        using (ctx.PushOpacity(room.Cleared && room.Visibility == RoomVisibility.Visited ? 0.45 : 1))
        using (ctx.PushTransform(Matrix.CreateScale(40 / 24.0, 40 / 24.0) * Matrix.CreateTranslation(box.X + 18, box.Y + 9)))
            ctx.DrawGeometry(null, new Pen(B(icon), 1.9, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icons[room.Kind]);
        if (!room.HasParty)
        {
            var t = Format(UiStrings.Get($"room.{KindId(room.Kind)}.name"), 12, label, true);
            ctx.DrawText(t, new Point(box.X + (box.Width - t.Width) / 2, box.Y + 9 + 40 + 3));
        }
        if (room.Cleared && room.Visibility == RoomVisibility.Visited)
        {
            var badge = new Rect(box.Right - 4 - 18, box.Y + 4, 18, 18);
            ctx.DrawEllipse(B("#3f6b4e"), new Pen(B("#efe3c6"), 1.5), badge.Center, 9, 9);
            var g = new StreamGeometry();
            using (var gc = g.Open())
            {
                gc.BeginFigure(new Point(badge.X + 18 * 4.5 / 16, badge.Y + 18 * 8.5 / 16), false);
                gc.LineTo(new Point(badge.X + 18 * 7 / 16, badge.Y + 18 * 11 / 16));
                gc.LineTo(new Point(badge.X + 18 * 11.5 / 16, badge.Y + 18 * 5.5 / 16));
                gc.EndFigure(false);
            }
            ctx.DrawGeometry(null, new Pen(B("#efe3c6"), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
        }
    }

    private void DrawDoors(DrawingContext ctx, DungeonMapState s)
    {
        foreach (var l in s.Links)
        {
            if (s.Find(l.A) is not { } a || s.Find(l.B) is not { } b) continue;
            if (a.Kind == RoomKind.Hall && b.Kind == RoomKind.Hall) continue;
            var both = a.Visibility == RoomVisibility.Visited && b.Visibility == RoomVisibility.Visited;
            var brush = B(both ? "#2b2118" : "#8a7b63");
            if (a.Row == b.Row)
            {
                var cx = Math.Max(a.Col, b.Col);
                ctx.DrawRectangle(brush, null, new Rect(OriginX + cx * Tile - 2, OriginY + a.Row * Tile + (l.Offset + 2) / 12 * Tile - 12.5, 4, 25));
            }
            else
            {
                var cy = Math.Max(a.Row, b.Row);
                ctx.DrawRectangle(brush, null, new Rect(OriginX + a.Col * Tile + (l.Offset + 2) / 12 * Tile - 12.5, OriginY + cy * Tile - 2, 25, 4));
            }
        }
    }

    /// <summary>A room the party can walk into now: a dashed gilt frame, so the player sees where a click works.</summary>
    private void DrawEnterable(DrawingContext ctx, MapRoom room)
    {
        var box = new Rect(OriginX + room.Col * Tile, OriginY + room.Row * Tile, Tile, Tile);
        ctx.DrawRectangle(null, new Pen(B("#a8801f"), 2, new DashStyle([2.5, 1.5], 0)), box.Deflate(1.5));
    }

    private void DrawParty(DrawingContext ctx, MapRoom room)
    {
        var box = new Rect(OriginX + room.Col * Tile, OriginY + room.Row * Tile, Tile, Tile);
        // You are here: a dashed rubric square round the room, and the four hero tokens along its foot.
        ctx.DrawRectangle(null, new Pen(B("#9e2a1f"), 1.5, new DashStyle([3.3, 2], 0)), box.Deflate(0.75));
        var tints = new[] { "#a8801f", "#2f4a7a", "#3f6b4e", "#8a4a12" };
        var x = box.X + (box.Width - (4 * 14 + 3 * 3)) / 2;
        foreach (var t in tints)
        {
            ctx.DrawRectangle(B(t), new Pen(B("#2b2118"), 1), new Rect(x + 0.5, box.Bottom - 6 - 14 + 0.5, 13, 13), 3, 3);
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
        head.Children.Add(new TextBlock { Text = m.Title, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, FontWeight = FontWeight.Bold, FontSize = 26, LineHeight = 32 });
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
