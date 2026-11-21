using Avalonia.Input;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Action indicator of the turn bar: a 34 px cut-corner square with one icon (boot = move, sword = standard, bolt = minor,
/// circular arrow = reaction); the name is in the tip. Used ones are dimmed.</summary>
public sealed class BzActionChip : Control
{
    private static readonly Dictionary<ActionKind, Geometry> Icons = new()
    {
        [ActionKind.Move] = Geometry.Parse("M8 3 H14 V12 C14 13.5 18 14.5 19 16.5 V19 H5 V15 L8 13.5 Z"),
        [ActionKind.Standard] = Geometry.Parse("M20 4 L10 14 M15 4 H20 V9 M7 11 L13 17 M9 15 L5 19 M3.5 20.5 L5 19"),
        [ActionKind.Minor] = Geometry.Parse("M13 3 L6 13 H11 L10 21 L18 10 H13 Z"),
        [ActionKind.Reaction] = Geometry.Parse("M18.5 8 A7.5 7.5 0 1 0 19.5 13 M19 3.5 V8.5 H14"),
    };

    public BzActionChip(ActionKind kind, ActionChipState state)
    {
        Kind = kind;
        State = state;
        Width = 34; Height = 34;
        Hover.SetTip(this, "turn." + kind.ToString().ToLowerInvariant());
    }

    public ActionKind Kind { get; }
    public ActionChipState State { get; }

    private static StreamGeometry Cut(double at, double size, double c)
    {
        var g = new StreamGeometry();
        using var gc = g.Open();
        gc.BeginFigure(new Point(at + c, at), true);
        foreach (var p in new[] { new Point(at + size - c, at), new Point(at + size, at + c), new Point(at + size, at + size - c), new Point(at + size - c, at + size), new Point(at + c, at + size), new Point(at, at + size - c), new Point(at, at + c) })
            gc.LineTo(p);
        gc.EndFigure(true);
        return g;
    }

    public override void Render(DrawingContext ctx)
    {
        var ready = State == ActionChipState.Ready;
        var reaction = Kind == ActionKind.Reaction;
        var fg = ready ? this.ColorOf("Text") : Color.Parse("#8a7f6d");
        var line = ready ? this.ColorOf(reaction ? "Cyan" : "Ember") : this.ColorOf("Hairline");
        ctx.DrawGeometry(new SolidColorBrush(line), null, Cut(0, 34, 6));
        ctx.DrawGeometry(new SolidColorBrush(Color.Parse(ready ? (reaction ? "#12303a" : "#2d2018") : "#1c1815")), null, Cut(1, 32, 5));
        using (ctx.PushTransform(Matrix.CreateScale(18 / 24.0, 18 / 24.0) * Matrix.CreateTranslation(8, 8)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(fg), 1.8 * 24 / 18, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icons[Kind]);
    }
}

/// <summary>A 52 px square button of the turn bar: move, power slot 1-4 (number, icon, rune sockets), or end turn.</summary>
public sealed class BzIconButton : Control
{
    private readonly Geometry _icon;
    private readonly string? _number;
    private readonly PowerSlotState _state;
    private readonly int _sockets, _filled;
    private readonly bool _outlined;

    public BzIconButton(string iconPath, string hoverId, PowerSlotState state = PowerSlotState.Available, int? number = null,
        int sockets = 0, int filled = 0, bool outlined = false)
    {
        _icon = Geometry.Parse(iconPath);
        _state = state;
        _number = number?.ToString();
        _sockets = sockets;
        _filled = filled;
        _outlined = outlined;
        Width = 52; Height = 52;
        Cursor = new Cursor(StandardCursorType.Hand);
        Focusable = state != PowerSlotState.Used;
        Hover.SetTip(this, hoverId);
    }

    public PowerSlotState SlotState => _state;

    private static StreamGeometry Cut(double at, double size, double c)
    {
        var g = new StreamGeometry();
        using var gc = g.Open();
        gc.BeginFigure(new Point(at + c, at), true);
        foreach (var p in new[] { new Point(at + size - c, at), new Point(at + size, at + c), new Point(at + size, at + size - c), new Point(at + size - c, at + size), new Point(at + c, at + size), new Point(at, at + size - c), new Point(at, at + c) })
            gc.LineTo(p);
        gc.EndFigure(true);
        return g;
    }

    /// <summary>Raised when the left button is released on the button (not for a used power).</summary>
    public event Action? Clicked;

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && _state != PowerSlotState.Used && new Rect(Bounds.Size).Contains(e.GetPosition(this))) Clicked?.Invoke();
    }

    public override void Render(DrawingContext ctx)
    {
        var selected = _state == PowerSlotState.Selected;
        var used = _state == PowerSlotState.Used;
        // TurnBar board: cut-corner square, 1 px outline (cut 6) around the fill (cut 5). Ready: GoldLine on Raised; selected: Ember on
        // #2d2018; used: Line on Panel; End turn: GoldLine on Panel.
        var fill = new SolidColorBrush(Color.Parse(selected ? "#2d2018" : used || _outlined ? "#1c1815" : "#242019"));
        var lineColour = selected ? this.ColorOf("Ember") : used ? this.ColorOf("Line") : this.ColorOf("GoldLine");
        ctx.DrawGeometry(new SolidColorBrush(lineColour), null, Cut(0, 52, 6));
        ctx.DrawGeometry(fill, null, Cut(1, 50, 5));

        var iconColour = selected ? this.ColorOf("Ember") : used ? Color.Parse("#8a7f6d") : this.ColorOf("Text");
        var dy = _sockets > 0 ? -4 : 0;
        using (ctx.PushTransform(Matrix.CreateScale(28 / 24.0, 28 / 24.0) * Matrix.CreateTranslation(12, 12 + dy)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(iconColour), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _icon);

        if (_number is not null)
        {
            var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
            var f = new FormattedText(_number, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family), 11,
                new SolidColorBrush(used ? Color.Parse("#8a7f6d") : this.ColorOf("TextSoft")));
            ctx.DrawText(f, new Point(selected ? 4 : 5, selected ? 1 : 2));
        }

        if (_sockets > 0)
        {
            var total = _sockets * 8 + (_sockets - 1) * 4;
            var x0 = (52 - total) / 2.0;
            for (var i = 0; i < _sockets; i++)
            {
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(new Point(x0 + i * 12 + 4, 52 - 4 - 8), true);
                    gc.LineTo(new Point(x0 + i * 12 + 8, 52 - 4 - 4));
                    gc.LineTo(new Point(x0 + i * 12 + 4, 52 - 4));
                    gc.LineTo(new Point(x0 + i * 12, 52 - 4 - 4));
                    gc.EndFigure(true);
                }
                var on = i < _filled;
                ctx.DrawGeometry(on ? new SolidColorBrush(this.ColorOf("Cyan")) : null, on ? null : new Pen(new SolidColorBrush(this.ColorOf("Faint")), 1), g);
            }
        }
    }
}

/// <summary>The surge button: drop icon, "Surge" and the surges left; dim once used.</summary>
public sealed class BzSurgeButton : Control
{
    private static readonly Geometry Drop = Geometry.Parse("M8 1 C11 5 13 8 13 10.5 A5 5 0 0 1 3 10.5 C3 8 5 5 8 1 Z");
    private readonly bool _available;
    private readonly int _left;

    /// <summary>Raised when the left button is released on an available surge button.</summary>
    public event Action? Clicked;

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && _available && new Rect(Bounds.Size).Contains(e.GetPosition(this))) Clicked?.Invoke();
    }

    public BzSurgeButton(bool available, int left)
    {
        _available = available;
        _left = left;
        Height = 52;
        Focusable = available;
        Cursor = new Cursor(StandardCursorType.Hand);
        Hover.SetTip(this, available ? "turn.surge" : "turn.surge.used");
    }

    private FormattedText Text(string s, double size, FontWeight weight, Color c)
    {
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, weight), size, new SolidColorBrush(c));
    }

    protected override Size MeasureOverride(Size available) =>
        new(16 + 18 + 8 + Text("Surge", 16, FontWeight.Bold, Colors.White).Width + 8 + Text($"{_left} left", 14, FontWeight.Medium, Colors.White).Width + 16, 52);

    public override void Render(DrawingContext ctx)
    {
        // Kit secondary button shape: cut corners, Gold outline on the secondary fill; Locked look once used.
        var colour = _available ? this.ColorOf("Parchment") : Color.Parse("#6f6556");
        var box = new Rect(Bounds.Size);
        ctx.DrawGeometry(new SolidColorBrush(this.ColorOf(_available ? "Gold" : "Line")), null, Kit.CutCorners(box, 0, 9));
        ctx.DrawGeometry(new SolidColorBrush(Color.Parse(_available ? "#2b2113" : "#1c1815")), null, Kit.CutCorners(box, 1, 8));
        using (ctx.PushTransform(Matrix.CreateScale(18 / 16.0, 18 / 16.0) * Matrix.CreateTranslation(16, 17)))
            ctx.DrawGeometry(new SolidColorBrush(this.ColorOf(_available ? "Cyan" : "Faint")), null, Drop);
        var name = Text("Surge", 16, FontWeight.Bold, colour);
        ctx.DrawText(name, new Point(16 + 18 + 8, (52 - name.Height) / 2));
        var left = Text($"{_left} left", 14, FontWeight.Medium, this.ColorOf("TextSoft"));
        ctx.DrawText(left, new Point(16 + 18 + 8 + name.Width + 8, (52 - left.Height) / 2));
    }
}

/// <summary>The turn bar (TurnBar, TurnBarStates): active hero, the four action chips, move, power slots, surge and end turn.
/// A stunned or downed hero dims the whole bar with a message.</summary>
public sealed class BzTurnBar : UserControl
{
    private const string MoveIcon = "M12 3 V21 M3 12 H21 M12 3 L9 6 M12 3 L15 6 M12 21 L9 18 M12 21 L15 18 M3 12 L6 9 M3 12 L6 15 M21 12 L18 9 M21 12 L18 15";
    private const string EndIcon = "M7 3 H17 M7 21 H17 M8 3 V7 L12 12 L16 7 V3 M8 21 V17 L12 12 L16 17 V21";

    public BzTurnBar(TurnBarModel m, ICombatActions? actions = null)
    {
        Model = m;
        Height = 78;

        var hero = new BzPortrait { ClassBrush = new SolidColorBrush(Color.Parse(m.HeroTint)), Size = 48, VerticalAlignment = VerticalAlignment.Center };

        var chips = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
            Children = { new BzActionChip(ActionKind.Move, m.Move), new BzActionChip(ActionKind.Standard, m.Standard), new BzActionChip(ActionKind.Minor, m.Minor), new BzActionChip(ActionKind.Reaction, m.Reaction) },
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(hero);
        row.Children.Add(chips);
        row.Children.Add(Divider());
        var moveButton = new BzIconButton(MoveIcon, "turn.movebutton", m.MoveAvailable ? PowerSlotState.Available : PowerSlotState.Used);
        if (actions is not null) moveButton.Clicked += actions.MoveClicked;
        row.Children.Add(moveButton);
        row.Children.Add(Divider());
        foreach (var p in m.Powers)
        {
            var b = new BzIconButton(p.IconPath, p.HoverId, p.State, p.Number, p.Sockets, p.SocketsFilled);
            if (actions is not null) { int n = p.Number; b.Clicked += () => actions.PowerClicked(n); }
            row.Children.Add(b);
        }

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        var surge = new BzSurgeButton(m.SurgeAvailable, m.SurgesLeft);
        if (actions is not null) surge.Clicked += actions.SurgeClicked;
        right.Children.Add(surge);
        right.Children.Add(Divider());
        var end = new BzIconButton(EndIcon, "turn.end", outlined: true);
        if (actions is not null) end.Clicked += actions.EndTurnClicked;
        right.Children.Add(end);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        grid.Children.Add(row);
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        var overlay = new Grid();
        overlay.Children.Add(grid);
        if (m.LostTitle is not null)
        {
            overlay.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#14110f"), 0.82), CornerRadius = new CornerRadius(10),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = m.LostTitle, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Gold") },
                        new TextBlock { Text = m.LostText ?? "", FontSize = 18, Foreground = ShellRes.Brush("TextSoft") },
                    },
                },
            });
        }

        // DSUsage: the action bar is a Level 2 frame (board: 1264 x 78, content 30 px from the edge).
        Content = new BzFrame { Level = 2, Padding = new Thickness(25, 0), Content = overlay };
    }

    public TurnBarModel Model { get; }

    private static Control Divider() => new Border { Width = 1, Height = 44, Background = ShellRes.Brush("Line"), Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };
}
