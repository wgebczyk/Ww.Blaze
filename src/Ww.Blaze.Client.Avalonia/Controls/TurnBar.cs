using Avalonia.Input;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Action chip of the turn bar: a pill with an icon and the action's name; used ones are struck out.</summary>
public sealed class BzActionChip : Control
{
    private static readonly Dictionary<ActionKind, (string Name, Geometry Icon)> Kinds = new()
    {
        [ActionKind.Move] = ("Move", Geometry.Parse("M2 7 H12 M8 3 L12 7 L8 11")),
        [ActionKind.Standard] = ("Standard", Geometry.Parse("M3 11 L11 3 M7 3 H11 V7")),
        [ActionKind.Minor] = ("Minor", Geometry.Parse("M3 7 H11 M7 3 V11")),
        [ActionKind.Reaction] = ("Reaction", Geometry.Parse("M11 4 A4.5 4.5 0 1 0 11.5 9 M11 1.5 V4.5 H8")),
    };

    public BzActionChip(ActionKind kind, ActionChipState state)
    {
        Kind = kind;
        State = state;
        Hover.SetTip(this, "turn." + kind.ToString().ToLowerInvariant());
    }

    public ActionKind Kind { get; }
    public ActionChipState State { get; }

    private FormattedText Label(Color colour)
    {
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(Kinds[Kind].Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyle.Normal, FontWeight.Bold), 14, new SolidColorBrush(colour));
    }

    protected override Size MeasureOverride(Size available) => new(10 + 14 + 6 + Label(Colors.White).Width + 10, 30);

    public override void Render(DrawingContext ctx)
    {
        Color fg, bd;
        IBrush? bg;
        if (State == ActionChipState.Ready)
        {
            var reaction = Kind == ActionKind.Reaction;
            fg = this.ColorOf("Text");
            bd = reaction ? this.ColorOf("Cyan") : this.ColorOf("Ember");
            bg = new SolidColorBrush(Color.Parse(reaction ? "#12303a" : "#2d2018"));
        }
        else { fg = Color.Parse("#8a7f6d"); bd = this.ColorOf("Hairline"); bg = null; }

        var box = new Rect(0.5, 0.5, Bounds.Width - 1, Bounds.Height - 1);
        ctx.DrawRectangle(bg, new Pen(new SolidColorBrush(bd), 1), box, 15, 15);
        using (ctx.PushTransform(Matrix.CreateTranslation(10, (Bounds.Height - 14) / 2)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(fg), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Kinds[Kind].Icon);
        var label = Label(fg);
        var pos = new Point(10 + 14 + 6, (Bounds.Height - label.Height) / 2);
        ctx.DrawText(label, pos);
        if (State == ActionChipState.Used)
            ctx.DrawLine(new Pen(new SolidColorBrush(fg), 1), new Point(pos.X, Bounds.Height / 2), new Point(pos.X + label.Width, Bounds.Height / 2));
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
        IBrush fill = new SolidColorBrush(Color.Parse(selected ? "#2d2018" : used ? "#1c1815" : _outlined ? "#00000000" : "#242019"));
        var lineColour = selected ? this.ColorOf("Ember") : _outlined ? this.ColorOf("Faint") : used ? this.ColorOf("Line") : this.ColorOf("Line");
        var thick = selected ? 2.0 : 1.0;
        var pen = new Pen(new SolidColorBrush(lineColour), thick, used ? new DashStyle([3, 3], 0) : null);
        ctx.DrawRectangle(fill, pen, new Rect(thick / 2, thick / 2, 52 - thick, 52 - thick), 10, 10);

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
        var colour = _available ? this.ColorOf("Cyan") : this.ColorOf("Faint");
        var border = _available ? this.ColorOf("Cyan") : this.ColorOf("Hairline");
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(border), 1), new Rect(0.5, 0.5, Bounds.Width - 1, Bounds.Height - 1), 10, 10);
        using (ctx.PushTransform(Matrix.CreateScale(18 / 16.0, 18 / 16.0) * Matrix.CreateTranslation(16, 17)))
            ctx.DrawGeometry(new SolidColorBrush(colour), null, Drop);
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
        Height = 68;

        var tint = Color.Parse(m.HeroTint);
        var hero = new Border
        {
            Width = 48, Height = 48, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(tint),
            BorderBrush = ShellRes.Brush("Text"), BorderThickness = new Thickness(3),
            Child = new TextBlock { Text = m.HeroLetter, FontSize = 22, FontWeight = FontWeight.Bold, LineHeight = 26, Foreground = ShellRes.Brush("Ground"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };

        var chips = new StackPanel
        {
            Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new BzActionChip(ActionKind.Move, m.Move), new BzActionChip(ActionKind.Standard, m.Standard) } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new BzActionChip(ActionKind.Minor, m.Minor), new BzActionChip(ActionKind.Reaction, m.Reaction) } },
            },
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

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(12, 0) };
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

        Content = new Border
        {
            Background = ShellRes.Brush("Panel"), BorderBrush = ShellRes.Brush("Line"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Child = overlay,
        };
    }

    public TurnBarModel Model { get; }

    private static Control Divider() => new Border { Width = 1, Height = 44, Background = ShellRes.Brush("Line"), Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };
}
