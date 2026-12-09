using Avalonia.Input;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>The Move icon: a right foot, tilted 20 degrees to the right: the outline is stroked, the three toes (all the same size) are filled.</summary>
internal static class FootIcon
{
    public const string Outline = "M7.74 21.94 C6.33 21.43 5.90 19.99 6.54 18.53 C7.45 16.30 7.95 14.36 8.04 12.05 C8.21 9.56 9.47 7.25 12.94 7.66 C16.15 8.19 18.31 10.46 17.04 12.77 C16.01 14.74 12.75 14.61 11.49 16.92 C10.91 18.20 11.11 19.13 10.70 20.25 C10.19 21.66 9.06 22.42 7.74 21.94 Z";
    public const string Toes = "M16.70 6.26 A1.35 1.65 20 1 0 19.23 7.18 A1.35 1.65 20 1 0 16.70 6.26 Z M13.97 4.10 A1.35 1.65 20 1 0 16.51 5.02 A1.35 1.65 20 1 0 13.97 4.10 Z M10.60 3.72 A1.35 1.65 20 1 0 13.13 4.64 A1.35 1.65 20 1 0 10.60 3.72 Z";
}

/// <summary>Action indicator of the turn bar (kit "Turn bar"): an icon and a small-caps word. A ready action is underlined in its
/// colour (ink; reaction lapis), a used one is struck out in faint ink; a Minor with no minor power is dim.</summary>
public sealed class BzActionChip : Control
{
    private static readonly Dictionary<ActionKind, Geometry> Icons = new()
    {
        [ActionKind.Move] = Geometry.Parse(FootIcon.Outline),   // a right foot: the toes are filled (FootIcon.Toes)
        [ActionKind.Standard] = Geometry.Parse("M20 4 L10 14 M15 4 H20 V9 M7 11 L13 17 M9 15 L5 19 M3.5 20.5 L5 19"),
        [ActionKind.Minor] = Geometry.Parse("M12 3 L20 12 L12 21 L4 12 Z"),
        [ActionKind.Reaction] = Geometry.Parse("M9 6 L4 11 L9 16 M4 11 H14 C17.5 11 20 13.5 20 17"),
    };

    public BzActionChip(ActionKind kind, ActionChipState state)
    {
        Kind = kind;
        State = state;
        Hover.SetTip(this, "turn." + kind.ToString().ToLowerInvariant());
    }

    public ActionKind Kind { get; }
    public ActionChipState State { get; }

    private static readonly Geometry FootToes = Geometry.Parse(FootIcon.Toes);

    private const double CellWidth = 26, CellHeight = 22, IconSize = 16;

    protected override Size MeasureOverride(Size available) => new(CellWidth, CellHeight);

    public override void Render(DrawingContext ctx)
    {
        var ready = State == ActionChipState.Ready;
        var reaction = Kind == ActionKind.Reaction;
        var ink = this.ColorOf("Ink");
        var accent = reaction ? this.ColorOf("Lapis") : ink;
        var colour = ready ? accent : Color.Parse(State == ActionChipState.Used ? Palette.Hex.InkFaint : Palette.Hex.ChipSpent);
        var w = Bounds.Width; var h = Bounds.Height;
        var left = (w - IconSize) / 2; var top = (h - 2 - IconSize) / 2;
        using (ctx.PushTransform(Matrix.CreateScale(IconSize / 24.0, IconSize / 24.0) * Matrix.CreateTranslation(left, top)))
        {
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(colour), 1.8 * 24 / IconSize, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icons[Kind]);
            if (Kind == ActionKind.Move) ctx.DrawGeometry(new SolidColorBrush(colour), null, FootToes);
        }
        if (ready)
            ctx.DrawRectangle(new SolidColorBrush(accent), null, new Rect(2, h - 2, w - 4, 2));
    }
}

/// <summary>A 58 px square button of the turn bar: move, power slot 1-4 (number, icon, rune sockets), or end turn.</summary>
public sealed class BzIconButton : Control
{
    private readonly Geometry _icon;
    private readonly Geometry? _fill;   // a part of the icon drawn filled (the toes of the foot)
    private readonly string? _number;
    private readonly PowerSlotState _state;
    private readonly int _sockets, _filled;
    private readonly bool _outlined;
    private readonly PowerIconEntry? _entry;   // the power's icon of the design (frame, glyph, badges); null draws the plain icon path

    public BzIconButton(string iconPath, string hoverId, PowerSlotState state = PowerSlotState.Available, int? number = null,
        int sockets = 0, int filled = 0, bool outlined = false, string? fillPath = null, PowerIconEntry? entry = null)
    {
        _entry = entry;
        _icon = Geometry.Parse(iconPath);
        _fill = fillPath is null ? null : Geometry.Parse(fillPath);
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

    protected override Size MeasureOverride(Size available) => _outlined ? new Size(EndWidth, 42) : _entry is not null ? new Size(58 + PowerIcons.BadgeOverhang, 58 + PowerIcons.BadgeOverhang) : new Size(58, 58);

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
            ctx.DrawRectangle(new SolidColorBrush(hot ? Palette.InkHover : ink), null, new Rect(0, 0, w, h));
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(hot ? this.ColorOf("Gilt") : Palette.ButtonInner), 1), new Rect(2.5, 2.5, w - 5, h - 5));
            var text = new FormattedText("End turn", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(title, FontStyle.Normal, FontWeight.Bold), 17, new SolidColorBrush(this.ColorOf("Paper")));
            var tx = (w - text.Width + 26) / 2;
            using (ctx.PushTransform(Matrix.CreateScale(18 / 24.0, 18 / 24.0) * Matrix.CreateTranslation(tx - 26, (h - 18) / 2)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(this.ColorOf("Paper")), 1.8 * 24 / 18, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _icon);
            ctx.DrawText(text, new Point(tx, (h - text.Height) / 2));
            return;
        }

        // Power slot: a Level 1 paper square, Current (gilt rule and glow) when selected, faded when used.
        if (selected)
            ctx.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, _entry is null ? w : 58, _entry is null ? h : 58), _entry is null ? 0 : 9, _entry is null ? 0 : 9, new BoxShadows(new BoxShadow { Blur = 8, Color = Palette.Alpha(Palette.GiltGlow, 0x80) }));
        if (_entry is not null)
        {
            // the design's icon: frame by how often, glyph, badges; the hotkey stays top left, the rune pips move bottom left
            PowerIcons.Draw(ctx, new Rect(0, 0, 58, 58), _entry, selected ? PowerIconState.Selected : used ? PowerIconState.Used : PowerIconState.Normal);
            if (_number is not null)
                ctx.DrawText(new FormattedText(_number, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 11,
                    new SolidColorBrush(used ? Palette.InkFaint : this.ColorOf("InkSoft"))), new Point(7, 5));
            for (var i = 0; i < _sockets; i++) DrawPip(ctx, new Point(11 + i * 10, 58 - 11), i < _filled);
            return;
        }
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(used ? Palette.Hex.PaperFaded : Palette.Hex.Paper)), null, new Rect(0, 0, w, h));
        ctx.DrawRectangle(null, used ? new Pen(new SolidColorBrush(this.ColorOf("InkFaint")), 1, new DashStyle([3, 2], 0))
            : selected ? new Pen(new SolidColorBrush(this.ColorOf("Gilt")), 1.5) : new Pen(new SolidColorBrush(ink, 0.55), 1), new Rect(0.5, 0.5, w - 1, h - 1));

        var iconColour = selected ? this.ColorOf("GiltInk") : used ? Palette.InkFaint : ink;
        var dy = _sockets > 0 ? -4 : 0;
        using (ctx.PushTransform(Matrix.CreateScale(28 / 24.0, 28 / 24.0) * Matrix.CreateTranslation(15, 15 + dy)))
        {
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(iconColour), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _icon);
            if (_fill is not null) ctx.DrawGeometry(new SolidColorBrush(iconColour), null, _fill);
        }

        if (_number is not null)
        {
            var f = new FormattedText(_number, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 11,
                new SolidColorBrush(used ? Palette.InkFaint : this.ColorOf("InkSoft")));
            ctx.DrawText(f, new Point(5, 2));
        }

        // Rune sockets: 7 px diamonds bottom right, lapis, solid when socketed.
        for (var i = 0; i < _sockets; i++) DrawPip(ctx, new Point(w - 5 - 3.5 - (_sockets - 1 - i) * 10, h - 4 - 3.5), i < _filled);
    }

    private void DrawPip(DrawingContext ctx, Point c, bool filled)
    {
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            gc.BeginFigure(new Point(c.X, c.Y - 4.5), true);
            gc.LineTo(new Point(c.X + 4.5, c.Y)); gc.LineTo(new Point(c.X, c.Y + 4.5)); gc.LineTo(new Point(c.X - 4.5, c.Y));
            gc.EndFigure(true);
        }
        var lapis = this.ColorOf("Lapis");
        ctx.DrawGeometry(filled ? new SolidColorBrush(lapis) : null, new Pen(new SolidColorBrush(lapis), 1), g);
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
        var colour = _available ? this.ColorOf("Ink") : Palette.Disabled;
        ctx.DrawRectangle(null, _available ? new Pen(new SolidColorBrush(this.ColorOf("Ink")), 1.5) : new Pen(new SolidColorBrush(Palette.DashedEdge), 1.5, new DashStyle([3, 2], 0)),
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
    private sealed class HeroToken(string letter, Color tint, double size = 44) : Control
    {
        protected override Size MeasureOverride(Size available) => new(size, size);

        public override void Render(DrawingContext ctx) =>
            InitiativeBadge.Draw(ctx, true, default, size, this.ColorOf("Paper"), this.ColorOf("Ink"), this.ColorOf("Rubric"), tint, letter, acting: true);
    }

    private const string MoveIcon = FootIcon.Outline;   // a right foot turned 20 degrees: the Move button walks (the indicator beside it only says whether the move is still there)
    private const string EndIcon = "M7 3 H17 M7 21 H17 M8 3 V7 L12 12 L16 7 V3 M8 21 V17 L12 12 L16 17 V21";

    public BzTurnBar(TurnBarModel m, ICombatActions? actions = null, bool room = false)
    {
        Model = m;
        if (room) { BuildRoom(m, actions); return; }
        Height = 96; // the Level 2 frame takes ~39 px of outset and inset, the 58 px buttons need room inside it

        var hero = new HeroToken(m.HeroLetter, Pigments.For(m.HeroTint)) { VerticalAlignment = VerticalAlignment.Center };

        // the four action indicators: icons only, two by two (the name and rule are in the hover tip)
        var chips = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 6, RowSpacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var chipList = new[] { new BzActionChip(ActionKind.Move, m.Move), new BzActionChip(ActionKind.Standard, m.Standard), new BzActionChip(ActionKind.Minor, m.Minor), new BzActionChip(ActionKind.Reaction, m.Reaction) };
        for (var i = 0; i < chipList.Length; i++) { Grid.SetColumn(chipList[i], i % 2); Grid.SetRow(chipList[i], i / 2); chips.Children.Add(chipList[i]); }

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(hero);
        row.Children.Add(chips);
        row.Children.Add(Divider());
        var moveButton = new BzIconButton(MoveIcon, "turn.movebutton", m.MoveAvailable ? PowerSlotState.Available : PowerSlotState.Used, fillPath: FootIcon.Toes);
        if (actions is not null) moveButton.Clicked += actions.MoveClicked;
        row.Children.Add(moveButton);
        row.Children.Add(Divider());
        foreach (var p in m.Powers)
        {
            var b = new BzIconButton(p.IconPath, p.HoverId, p.State, p.Number, p.Sockets, p.SocketsFilled, entry: p.Icon);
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
                Background = new SolidColorBrush(Palette.Paper, 0.86),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = m.LostTitle, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Rubric") },
                        new TextBlock { Text = m.LostText ?? "", FontSize = 16, Foreground = ShellRes.Brush("InkSoft") },
                    },
                },
            });
        }

        // DSUsage: the action bar is a Level 2 frame (board: 1264 x 78, content 30 px from the edge).
        Content = new BzFrame { Level = 2, Padding = new Thickness(Space.Wide.Left, 0), Content = overlay };
    }

    private static IBrush Br(string hex) => new SolidColorBrush(Color.Parse(hex));

    /// <summary>The bottom bar of the Room layout (board P2Room): the hero whose turn it is (chip, name, Wounds, class line, HP), the four actions as underlined words, the powers with their names under them,
    /// and Surge with End turn.</summary>
    private void BuildRoom(TurnBarModel m, ICombatActions? actions)
    {
        Height = 172;
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        var h = m.Hero ?? new HeroBarModel(m.HeroLetter, "", 0, 1, 0, null);

        var chip = new HeroToken(m.HeroLetter, Pigments.For(m.HeroTint), 56) { VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        nameRow.Children.Add(new TextBlock { Text = h.Name, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 21, LineHeight = 25, Foreground = ShellRes.Brush("Ink") });
        var pips = new BzWoundPip { Total = 3, Filled = h.Wounds, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(pips, 1);
        nameRow.Children.Add(pips);
        var hpText = new TextBlock { FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        hpText.Inlines!.Add(new global::Avalonia.Controls.Documents.Run(h.Hp.ToString()) { FontWeight = FontWeight.Bold });
        hpText.Inlines.Add(new global::Avalonia.Controls.Documents.Run(" / " + h.MaxHp) { Foreground = ShellRes.Brush("InkSoft") });
        var hpRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        hpRow.Children.Add(new BzBar { Fraction = h.MaxHp <= 0 ? 0 : (double)h.Hp / h.MaxHp, Height = 5, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(hpText, 1);
        hpRow.Children.Add(hpText);
        var who = new StackPanel
        {
            Spacing = 4, Width = 170, VerticalAlignment = VerticalAlignment.Center,
            Children = { nameRow, new TextBlock { Text = h.Line, FontSize = 13, LineHeight = 15, FontStyle = FontStyle.Italic, Foreground = ShellRes.Brush("InkSoft"), TextTrimming = TextTrimming.CharacterEllipsis }, hpRow },
        };
        var hero = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center, Children = { chip, who } };

        // the four actions: icon and word on an underline (kit, N8): solid when ready (lapis for the reaction); Spent (used this turn) keeps
        // the word on a faded solid rule; Disabled (none this turn) is faint on a dashed rule. Nothing is struck through.
        Control Pill(ActionKind kind, ActionChipState state, string word, string? number = null)
        {
            bool ready = state == ActionChipState.Ready;
            var colour = kind == ActionKind.Reaction && ready ? Palette.Hex.Lapis : ready ? Palette.Hex.Ink : Palette.Hex.InkFaint;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new BzActionChip(kind, state));
            row.Children.Add(new TextBlock { Text = word, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 15, Foreground = Br(colour), VerticalAlignment = VerticalAlignment.Center });
            if (number is not null) row.Children.Add(new TextBlock { Text = number, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("InkSoft"), VerticalAlignment = VerticalAlignment.Center });
            var rule = new global::Avalonia.Controls.Shapes.Line
            {
                StartPoint = new Point(0, 1), EndPoint = new Point(1, 1), Stretch = Stretch.Fill, Height = 2, VerticalAlignment = VerticalAlignment.Bottom,
                Stroke = new SolidColorBrush(Color.Parse(colour), state == ActionChipState.Used ? .45 : 1), StrokeThickness = 2,
                StrokeDashArray = state == ActionChipState.Unavailable ? [2, 1.5] : null,
            };
            return new Border
            {
                Height = 40, Padding = new Thickness(4, 0), Opacity = state == ActionChipState.Unavailable ? .7 : 1,
                Child = new Grid { Children = { row, rule } },
            };
        }
        var movePill = Pill(ActionKind.Move, m.Move, "Move", h.MoveLeft is { } left && m.Move == ActionChipState.Ready ? left.ToString() : null);
        movePill.Cursor = new Cursor(StandardCursorType.Hand);
        if (actions is not null) movePill.PointerPressed += (_, _) => { if (m.MoveAvailable) actions.MoveClicked(); };
        var pills = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 4,
            Children =
            {
                movePill,
                Pill(ActionKind.Standard, m.Standard, "Standard"), Pill(ActionKind.Minor, m.Minor, "Minor"), Pill(ActionKind.Reaction, m.Reaction, "Reaction"),
            },
        };

        var powers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var p in m.Powers)
        {
            var b = new BzIconButton(p.IconPath, p.HoverId, p.State, p.Number, p.Sockets, p.SocketsFilled, entry: p.Icon) { HorizontalAlignment = HorizontalAlignment.Center };
            if (actions is not null) { int n = p.Number; b.Clicked += () => actions.PowerClicked(n); }
            if (p.UseCard)
            {
                Hover.SetTip(b, null);
                int slot = p.Number;
                b.PointerEntered += (_, _) => PowerHovered?.Invoke(slot, b);
                b.PointerExited += (_, _) => PowerHovered?.Invoke(null, b);
            }
            powers.Children.Add(new StackPanel { Spacing = 4, Width = 92, Children = { b, SmallLabel(p.Label ?? "", p.State == PowerSlotState.Used) } });
        }
        var middle = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { pills, powers } };

        var surge = new BzSurgeButton(m.SurgeAvailable, m.SurgesLeft) { HorizontalAlignment = HorizontalAlignment.Stretch };
        if (actions is not null) surge.Clicked += actions.SurgeClicked;
        var end = new BzButton { Content = "End turn", Kind = m.Powers.Any(p => p.State == PowerSlotState.Selected) ? ButtonKind.Secondary : ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        if (actions is not null) end.Click += (_, _) => actions.EndTurnClicked();
        var right = new StackPanel
        {
            Spacing = 10, Width = 190, VerticalAlignment = VerticalAlignment.Center,
            Children = { surge, end },
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { hero, Divider(), middle, Divider(), right } };
        var overlay = new Grid { Children = { row } };
        if (m.LostTitle is not null)
            overlay.Children.Add(new Border
            {
                Background = new SolidColorBrush(Palette.Paper, 0.86),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = m.LostTitle, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Rubric") },
                        new TextBlock { Text = m.LostText ?? "", FontSize = 16, Foreground = ShellRes.Brush("InkSoft") },
                    },
                },
            });
        Content = new BzFrame { Level = 2, Padding = new Thickness(Space.Wide.Left, 0), Content = overlay };
    }

    private static TextBlock SmallLabel(string text, bool dim = false) => new()
    {
        Text = text, FontSize = 13, LineHeight = 15, Width = 92, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        Foreground = ShellRes.Brush(dim ? "Dim" : "InkSoft"),
    };

    public TurnBarModel Model { get; }

    /// <summary>The pointer entered (slot number) or left (null) a power slot that shows a card.</summary>
    public event Action<int?, Control>? PowerHovered;

    private static Control Divider() => new Border { Width = 1, Height = 44, Background = ShellRes.Brush("Rule"), Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };
}
