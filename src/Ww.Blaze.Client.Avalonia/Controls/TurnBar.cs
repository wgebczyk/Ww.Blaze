using Avalonia.Input;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Action indicator of the turn bar (kit "Turn bar"): an icon and a small-caps word. A ready action is underlined in its
/// colour (ink; reaction lapis), a used one is struck out in faint ink; a Minor with no minor power is dim.</summary>
public sealed class BzActionChip : Control
{
    private static readonly Dictionary<ActionKind, Geometry> Icons = new()
    {
        [ActionKind.Move] = Geometry.Parse("M12 3 V21 M3 12 H21 M12 3 L9 6 M12 3 L15 6 M12 21 L9 18 M12 21 L15 18 M3 12 L6 9 M3 12 L6 15 M21 12 L18 9 M21 12 L18 15"),   // Parchment kit: four arrows
        [ActionKind.Standard] = Geometry.Parse("M20 4 L10 14 M15 4 H20 V9 M7 11 L13 17 M9 15 L5 19 M3.5 20.5 L5 19"),
        [ActionKind.Minor] = Geometry.Parse("M12 3 L20 12 L12 21 L4 12 Z"),
        [ActionKind.Reaction] = Geometry.Parse("M9 6 L4 11 L9 16 M4 11 H14 C17.5 11 20 13.5 20 17"),
    };

    public BzActionChip(ActionKind kind, ActionChipState state)
    {
        Kind = kind;
        State = state;
        Height = 44;
        Hover.SetTip(this, "turn." + kind.ToString().ToLowerInvariant());
    }

    public ActionKind Kind { get; }
    public ActionChipState State { get; }

    private FormattedText Label(Color c)
    {
        var family = Application.Current!.FindResource("BzTitleFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(Kind.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 15, new SolidColorBrush(c));
    }

    protected override Size MeasureOverride(Size available) => new(8 + 20 + 6 + Label(Colors.Black).Width + 8, 44);

    public override void Render(DrawingContext ctx)
    {
        var ready = State == ActionChipState.Ready;
        var reaction = Kind == ActionKind.Reaction;
        var ink = this.ColorOf("Ink");
        var accent = reaction ? this.ColorOf("Lapis") : ink;
        var colour = ready ? accent : Color.Parse(State == ActionChipState.Used ? "#8a7b63" : "#a89a80");
        var label = Label(ready ? ink : colour);
        var h = Bounds.Height;
        using (ctx.PushTransform(Matrix.CreateScale(20 / 24.0, 20 / 24.0) * Matrix.CreateTranslation(8, (h - 20) / 2)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(colour), 1.8 * 24 / 20, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icons[Kind]);
        var x = 8 + 20 + 6;
        var y = (h - label.Height) / 2;
        ctx.DrawText(label, new Point(x, y));
        if (State == ActionChipState.Used)
            ctx.DrawLine(new Pen(new SolidColorBrush(colour), 1.5), new Point(x, h / 2 + 1), new Point(x + label.Width, h / 2 + 1));
        if (ready)
            ctx.DrawRectangle(new SolidColorBrush(accent), null, new Rect(0, h - 2, Bounds.Width, 2));
    }
}

/// <summary>A 58 px square button of the turn bar: move, power slot 1-4 (number, icon, rune sockets), or end turn.</summary>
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

    protected override Size MeasureOverride(Size available) => _outlined ? new Size(EndWidth, 42) : new Size(58, 58);

    private const double EndWidth = 128;

    public override void Render(DrawingContext ctx)
    {
        var selected = _state == PowerSlotState.Selected;
        var used = _state == PowerSlotState.Used;
        var ink = this.ColorOf("Ink");
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        var title = Application.Current!.FindResource("BzTitleFont") as FontFamily ?? FontFamily.Default;
        var w = Bounds.Width; var h = Bounds.Height;

        if (_outlined)
        {
            // End turn: the screen's one primary, an ink slab with a double rule.
            var hot = IsPointerOver;
            ctx.DrawRectangle(new SolidColorBrush(hot ? Color.Parse("#3e3024") : ink), null, new Rect(0, 0, w, h));
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(hot ? this.ColorOf("Gilt") : Color.Parse("#6b5a45")), 1), new Rect(2.5, 2.5, w - 5, h - 5));
            var text = new FormattedText("End turn", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(title, FontStyle.Normal, FontWeight.Bold), 17, new SolidColorBrush(this.ColorOf("Paper")));
            var tx = (w - text.Width + 26) / 2;
            using (ctx.PushTransform(Matrix.CreateScale(18 / 24.0, 18 / 24.0) * Matrix.CreateTranslation(tx - 26, (h - 18) / 2)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(this.ColorOf("Paper")), 1.8 * 24 / 18, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _icon);
            ctx.DrawText(text, new Point(tx, (h - text.Height) / 2));
            return;
        }

        // Power slot: a Level 1 paper square, Current (gilt rule and glow) when selected, faded when used.
        if (selected)
            ctx.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h), 0, 0, new BoxShadows(new BoxShadow { Blur = 8, Color = Color.FromArgb(0x80, 0xc9, 0x96, 0x28) }));
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(used ? "#ddd3bd" : "#efe3c6")), null, new Rect(0, 0, w, h));
        ctx.DrawRectangle(null, used ? new Pen(new SolidColorBrush(this.ColorOf("InkFaint")), 1, new DashStyle([3, 2], 0))
            : selected ? new Pen(new SolidColorBrush(this.ColorOf("Gilt")), 1.5) : new Pen(new SolidColorBrush(ink, 0.55), 1), new Rect(0.5, 0.5, w - 1, h - 1));

        var iconColour = selected ? this.ColorOf("GiltInk") : used ? Color.Parse("#8a7b63") : ink;
        var dy = _sockets > 0 ? -4 : 0;
        using (ctx.PushTransform(Matrix.CreateScale(28 / 24.0, 28 / 24.0) * Matrix.CreateTranslation(15, 15 + dy)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(iconColour), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _icon);

        if (_number is not null)
        {
            var f = new FormattedText(_number, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 11,
                new SolidColorBrush(used ? Color.Parse("#8a7b63") : this.ColorOf("InkSoft")));
            ctx.DrawText(f, new Point(5, 2));
        }

        // Rune sockets: 7 px diamonds bottom right, lapis, solid when socketed.
        for (var i = 0; i < _sockets; i++)
        {
            var cx = w - 5 - 3.5 - (_sockets - 1 - i) * 10;
            var cy = h - 4 - 3.5;
            var g = new StreamGeometry();
            using (var gc = g.Open())
            {
                gc.BeginFigure(new Point(cx, cy - 4.5), true);
                gc.LineTo(new Point(cx + 4.5, cy)); gc.LineTo(new Point(cx, cy + 4.5)); gc.LineTo(new Point(cx - 4.5, cy));
                gc.EndFigure(true);
            }
            var lapis = this.ColorOf("Lapis");
            ctx.DrawGeometry(i < _filled ? new SolidColorBrush(lapis) : null, new Pen(new SolidColorBrush(lapis), 1), g);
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
        Height = 42;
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
        new(22 + 18 + 8 + Text("Surge", 17, FontWeight.Bold, Colors.White).Width + 8 + Text($"{_left} left", 13, FontWeight.Normal, Colors.White).Width + 22, 42);

    public override void Render(DrawingContext ctx)
    {
        // Kit secondary button: 1.5 px ink outline on paper; dashed and faint once the pool is used up.
        var box = new Rect(Bounds.Size);
        var colour = _available ? this.ColorOf("Ink") : Color.Parse("#7d6f5a");
        ctx.DrawRectangle(null, _available ? new Pen(new SolidColorBrush(this.ColorOf("Ink")), 1.5) : new Pen(new SolidColorBrush(Color.Parse("#9a8b72")), 1.5, new DashStyle([3, 2], 0)),
            new Rect(0.75, 0.75, box.Width - 1.5, box.Height - 1.5));
        using (ctx.PushTransform(Matrix.CreateScale(18 / 16.0, 18 / 16.0) * Matrix.CreateTranslation(22, 12)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(this.ColorOf(_available ? "Lapis" : "InkFaint")), 1.4, lineJoin: PenLineJoin.Round), Drop);   // an outline in the Parchment kit
        var title = Application.Current!.FindResource("BzTitleFont") as FontFamily ?? FontFamily.Default;
        var name = new FormattedText("Surge", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(title, FontStyle.Normal, FontWeight.Bold), 17, new SolidColorBrush(colour));
        ctx.DrawText(name, new Point(22 + 18 + 8, (42 - name.Height) / 2));
        var left = Text($"{_left} left", 13, FontWeight.Normal, this.ColorOf("InkSoft"));
        ctx.DrawText(left, new Point(22 + 18 + 8 + name.Width + 8, (42 - left.Height) / 2));
    }
}

/// <summary>The turn bar (TurnBar, TurnBarStates): active hero, the four action chips, move, power slots, surge and end turn.
/// A stunned or downed hero dims the whole bar with a message.</summary>
public sealed class BzTurnBar : UserControl
{
    /// <summary>The acting hero as the initiative bar draws him (Parchment kit "Turn bar"): a solid rounded square with the hero's letter.</summary>
    private sealed class HeroToken(string letter, Color tint) : Control
    {
        protected override Size MeasureOverride(Size available) => new(44, 44);

        public override void Render(DrawingContext ctx) =>
            InitiativeBadge.Draw(ctx, true, default, 44, this.ColorOf("Paper"), this.ColorOf("Ink"), this.ColorOf("Rubric"), tint, letter, acting: true);
    }

    private const string MoveIcon = "M8 3 H14 V12 C14 13.5 18 14.5 19 16.5 V19 H5 V15 L8 13.5 Z";   // a boot: the Move button walks (the chip beside it only says whether the move is still there)
    private const string EndIcon = "M7 3 H17 M7 21 H17 M8 3 V7 L12 12 L16 7 V3 M8 21 V17 L12 12 L16 17 V21";

    public BzTurnBar(TurnBarModel m, ICombatActions? actions = null)
    {
        Model = m;
        Height = 96; // the Level 2 frame takes ~39 px of outset and inset, the 58 px buttons need room inside it

        var hero = new HeroToken(m.HeroLetter, Pigments.For(m.HeroTint)) { VerticalAlignment = VerticalAlignment.Center };

        var chips = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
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
            if (p.UseCard)
            {
                // the power card replaces the one-line tip (live fights): the screen shows it near the slot while the pointer rests there
                Hover.SetTip(b, null);
                int slot = p.Number;
                b.PointerEntered += (_, _) => PowerHovered?.Invoke(slot, b);
                b.PointerExited += (_, _) => PowerHovered?.Invoke(null, b);
            }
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
                Background = new SolidColorBrush(Color.Parse("#efe3c6"), 0.86),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = m.LostTitle, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Rubric") },
                        new TextBlock { Text = m.LostText ?? "", FontSize = 18, Foreground = ShellRes.Brush("InkSoft") },
                    },
                },
            });
        }

        // DSUsage: the action bar is a Level 2 frame (board: 1264 x 78, content 30 px from the edge).
        Content = new BzFrame { Level = 2, Padding = new Thickness(25, 0), Content = overlay };
    }

    public TurnBarModel Model { get; }

    /// <summary>The pointer entered (slot number) or left (null) a power slot that shows a card.</summary>
    public event Action<int?, Control>? PowerHovered;

    private static Control Divider() => new Border { Width = 1, Height = 44, Background = ShellRes.Brush("Rule"), Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };
}
