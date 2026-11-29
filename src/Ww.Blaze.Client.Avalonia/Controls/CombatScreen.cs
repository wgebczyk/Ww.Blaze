using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

internal static class PanelText
{
    /// <summary>12 px bold caps with .08 em letter spacing (the board's small headings).</summary>
    public static TextBlock Caps(string text, string colour = "Muted") => new()
    {
        Text = text.ToUpperInvariant(), FontSize = 11, LineHeight = 14, FontWeight = FontWeight.Bold, LetterSpacing = 1.2,
        Foreground = ShellRes.Brush(colour),
    };
}

/// <summary>A creature in the aimed area as a small fixed-size chip: its grid token and a short value (hit chance, a dash without a line of sight, or the walking cost of an out-of-reach target). The rest is in the hover text.</summary>
public sealed class BzTargetChip : Control
{
    public const double ChipWidth = 92, ChipHeight = 36;
    private readonly string _short;
    private readonly bool _seen;
    private readonly bool _more;
    /// <summary>The creature can be seen from the origin (false: dashed and dim, no line of sight).</summary>
    public bool Seen => _seen;

    /// <param name="more">The chip is the "+N" that stands for creatures that do not fit: no token.</param>
    public BzTargetChip(string value, bool seen, string tip, bool more = false)
    {
        _short = value; _seen = seen; _more = more;
        Width = ChipWidth; Height = ChipHeight;
        ToolTip.SetTip(this, tip);
    }

    public override void Render(DrawingContext ctx)
    {
        var paper = this.ColorOf("Paper"); var ink = this.ColorOf("Ink");
        var box = new Rect(0.75, 0.75, ChipWidth - 1.5, ChipHeight - 1.5);
        ctx.DrawRectangle(new SolidColorBrush(_seen ? Color.Parse("#efe3c6") : Color.Parse("#ddd3bd")),
            _seen ? new Pen(new SolidColorBrush(ink, 0.55), 1) : new Pen(new SolidColorBrush(this.ColorOf("InkFaint")), 1, new DashStyle([3, 2], 0)), box);
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        double x = 8;
        if (!_more)
        {
            using (ctx.PushOpacity(_seen ? 1 : 0.55)) InitiativeBadge.Draw(ctx, false, new Point(6, 5), 26, paper, ink, this.ColorOf("Rubric"));
            x = 38;
        }
        var f = new FormattedText(_short, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 16,
            new SolidColorBrush(_seen ? this.ColorOf("Verdigris") : Color.Parse("#8a7b63")));
        ctx.DrawText(f, new Point(x + (ChipWidth - x - 8 - f.Width) / 2, (ChipHeight - f.Height) / 2));
    }
}

/// <summary>The targeting panel: a Current Level 2 frame with a row of target chips, Cancel, and Confirm as the one primary. It never changes height: a hovered target brings and takes away chips, and the log under the panel must not move with them.
/// What a chip says in full (damage, why it is out of reach) is in its hover text.</summary>
public sealed class BzTargetsPanel : UserControl
{
    public const double PanelHeight = 162;
    private const int MaxChips = 4;

    public BzTargetsPanel(TargetsModel m, ICombatActions? actions = null)
    {
        Width = 470;
        Height = PanelHeight;
        string extra = string.IsNullOrEmpty(m.Note) ? "" : "\n" + m.Note;
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Height = BzTargetChip.ChipHeight, Margin = new Thickness(0, 8, 0, 10) };
        var shown = m.Rows.Count > MaxChips ? m.Rows.Take(MaxChips - 1).ToList() : m.Rows.ToList();
        foreach (var t in shown) chips.Children.Add(new BzTargetChip(t.Short.Length > 0 ? t.Short : "·", t.HasLineOfSight, $"{t.Name}: {t.Text}{extra}"));
        if (m.Rows.Count > shown.Count)
            chips.Children.Add(new BzTargetChip($"+{m.Rows.Count - shown.Count}", true, string.Join("\n", m.Rows.Skip(shown.Count).Select(t => $"{t.Name}: {t.Text}")), more: true));
        if (m.Rows.Count == 0) chips.Children.Add(new TextBlock { Text = m.Note ?? "Point at a target.", FontSize = 14, FontStyle = FontStyle.Italic, Foreground = ShellRes.Brush("Dim"), VerticalAlignment = VerticalAlignment.Center });

        var cancel = new BzButton { Content = "Cancel", Kind = ButtonKind.Ghost };
        var confirm = new BzButton { Content = m.ConfirmText, Kind = ButtonKind.Primary, IsEnabled = m.CanConfirm };
        if (actions is not null) { cancel.Click += (_, _) => actions.CancelClicked(); confirm.Click += (_, _) => actions.ConfirmClicked(); }
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Children = { cancel, confirm },
        };
        // the explanation sits beside the buttons: up to three small lines, the rest of the row
        var note = new TextBlock
        {
            Text = m.Rows.Count == 0 ? "" : m.Note ?? "", FontSize = 12.5, LineHeight = 15, MaxLines = 3, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = ShellRes.Brush("InkSoft"), FontStyle = FontStyle.Italic, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
        };
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Height = 48 };
        bottom.Children.Add(note);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);

        Content = new BzFrame
        {
            Level = 2, State = FrameState.Current, Padding = new Thickness(16, 12),
            Content = new StackPanel { Children = { PanelText.Caps(m.Heading, "Rubric"), chips, bottom } },
        };
    }
}

/// <summary>The combat log: Level 1 rows, the dice in the tip and the consequence in the long hover (ids on each row).</summary>
public sealed class BzCombatLog : UserControl
{
    /// <param name="framed">false in the docked log of the Room layout: the dock is the panel, so no frame of its own.</param>
    public BzCombatLog(CombatLogModel m, double width = 470, bool framed = true)
    {
        Width = width;
        var title = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        title.Children.Add(new TextBlock { Text = "Combat log", Classes = { "frame-title" } });
        var hint = new TextBlock { Text = "hover a row", Classes = { "voice" }, FontSize = 13, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumn(hint, 1);
        title.Children.Add(hint);

        var divider = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 10, Margin = new Thickness(0, 0, 0, 6) };
        divider.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center });
        var round = PanelText.Caps($"Round {m.Round - m.Rows.Count(r => r.RoundDivider)}");   // the round of the first row shown; dividers inside the list open the later ones
        Grid.SetColumn(round, 1);
        divider.Children.Add(round);
        var line2 = new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(line2, 2);
        divider.Children.Add(line2);
        var startsWithDivider = m.Rows.Count > 0 && m.Rows[0].RoundDivider;   // the rows already open with their own round divider


        // Kit .log-row: no frame, one rule underneath; who in ink, outcome bold in its colour.
        var rows = new StackPanel();
        if (!startsWithDivider) rows.Children.Add(divider);
        foreach (var r in m.Rows)
        {
            if (r.RoundDivider) { rows.Children.Add(RoundDividerRow(r.Text)); continue; }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
            var who = new TextBlock { FontSize = 14, LineHeight = 19, TextTrimming = TextTrimming.CharacterEllipsis };
            who.Inlines!.Add(new Run(r.Text));
            if (r.Power is not null) who.Inlines.Add(new Run(" · " + r.Power) { FontStyle = FontStyle.Italic, Foreground = ShellRes.Brush("InkSoft") });
            g.Children.Add(who);
            var res = new TextBlock
            {
                Text = r.Result, FontSize = 14, LineHeight = 19, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush(ToneColour(r.Tone)), VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(res, 1);
            g.Children.Add(res);
            var row = new Border { Padding = new Thickness(6, 3), BorderBrush = ShellRes.Brush("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, 1), Child = g }; // fills the panel, whatever the frame's reserved outset leaves
            Hover.SetTip(row, r.HoverId);
            rows.Children.Add(row);
        }

        // The log takes the height the column leaves it and never more: the header stays, the rows scroll and keep the newest in view, so a long log cannot push the column around.
        var scroll = new ScrollViewer
        {
            Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        scroll.ScrollChanged += (_, e) => { if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0) scroll.ScrollToEnd(); };
        scroll.AttachedToVisualTree += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(scroll.ScrollToEnd);
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { title, scroll } };
        Grid.SetRow(scroll, 1);
        if (framed) Content = new BzFrame { Level = 2, Padding = new Thickness(16, 12), Content = body };
        else Content = body;
    }

    /// <summary>"Round N" between rules, where a round starts in the log; the rows of the rounds before stay above it.</summary>
    private static Control RoundDividerRow(string text)
    {
        var d = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 10, Margin = new Thickness(0, 6, 0, 6) };
        d.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center });
        var t = PanelText.Caps(text);
        Grid.SetColumn(t, 1);
        d.Children.Add(t);
        var l2 = new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(l2, 2);
        d.Children.Add(l2);
        return d;
    }

    private static string ToneColour(LogTone t) => t switch
    {
        LogTone.Hurt => "Red",
        LogTone.Good or LogTone.Hit => "Green",
        LogTone.Note => "Gold",
        _ => "Dim",
    };
}

/// <summary>Legend under the grid: small swatches with a name, each a hover target (map key as small tips).</summary>
public sealed class BzMapKey : UserControl
{
    private static readonly (string Id, string Name)[] Items =
    [
        ("key.wall", "Wall"), ("key.pillar", "Pillar"), ("key.door", "Door"), ("key.entrance", "Entrance"),
        ("key.rubble", "Rubble"), ("key.reach", "Reach"), ("key.area", "Area"), ("key.hatched", "No line of sight"),   // Parchment kit "Combat" map key
    ];

    /// <summary>An 18 px swatch drawn like the thing it names (kit: map key).</summary>
    private sealed class Swatch(string id) : Control
    {
        protected override Size MeasureOverride(Size available) => new(18, 18);

        public override void Render(DrawingContext ctx)
        {
            var box = new Rect(0.5, 0.5, 17, 17);
            var ink = new SolidColorBrush(Color.Parse("#2b2118"));
            var edge = new Pen(new SolidColorBrush(Color.FromArgb(90, 43, 33, 24)), 1);
            void Stripes(Color c, double pitch, double w, bool up)
            {
                var pen = new Pen(new SolidColorBrush(c), w);
                using (ctx.PushClip(box))
                    for (double x = -18; x < 36; x += pitch * Math.Sqrt(2))
                        ctx.DrawLine(pen, up ? new Point(x, 18) : new Point(x, 0), up ? new Point(x + 18, 0) : new Point(x + 18, 18));
            }
            switch (id)
            {
                case "key.wall":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#cdbb93")), new Pen(ink, 1.5), box);
                    Stripes(Color.Parse("#2b2118"), 4, 1.5, true);
                    break;
                case "key.pillar":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e9d9b0")), edge, box);
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#cdbb93")), new Pen(ink, 1.3), new RoundedRect(new Rect(3.5, 3.5, 11, 11), 2.5));
                    Stripes(Color.Parse("#2b2118"), 4, 1.2, true);
                    break;
                case "key.entrance":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e9d9b0")), edge, box);
                    ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#a8801f")), 2), new Point(2.5, 1), new Point(2.5, 17));
                    ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#a8801f")), 2), new Point(15.5, 1), new Point(15.5, 17));
                    ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#9e2a1f")), 1.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Geometry.Parse("M7 5 L11.5 9 L7 13"));
                    break;
                case "key.door":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e9d9b0")), edge, box);
                    ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#a8801f")), 3, new DashStyle([1.3, 1], 0)), new Point(1, 9), new Point(17, 9));
                    break;
                case "key.rubble":
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(26, 90, 62, 30)), edge, box);
                    foreach (var (x, y, r) in new[] { (5.0, 6.0, 2.4), (12.0, 5.0, 1.4), (11.0, 12.0, 2.6), (4.0, 14.0, 1.4) })
                        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#c9b285")), new Pen(ink, 1), new Point(x, y), r, r);
                    break;
                case "key.reach":
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(46, 47, 74, 122)), new Pen(new SolidColorBrush(Color.FromArgb(150, 47, 74, 122)), 1), box);
                    break;
                case "key.area":
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(51, 158, 42, 31)), new Pen(new SolidColorBrush(Color.FromArgb(170, 158, 42, 31)), 1), box);
                    break;
                default:
                    ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 158, 42, 31)), 1), box);
                    Stripes(Color.FromArgb(153, 158, 42, 31), 3, 1.2, false);
                    break;
            }
        }
    }

    public BzMapKey()
    {
        // CombatIlluminated: a Level 1 strip under the combat log, caption and items wrapping (gap 12 x 6).
        Width = 470;
        var g = new WrapPanel { ItemSpacing = 12, LineSpacing = 6 };
        var caption = PanelText.Caps("Map key");
        caption.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(caption);
        for (var i = 0; i < Items.Length; i++)
        {
            var (id, name) = Items[i];
            var item = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            item.Children.Add(new Swatch(id) { VerticalAlignment = VerticalAlignment.Center });
            item.Children.Add(new TextBlock { Text = name, FontSize = 13, LineHeight = 18 });
            Hover.SetTip(item, id);
            g.Children.Add(item);
        }
        // 4 px in on each side: the Level 2 panels above have their paper inside the inner rule, and the key's single rule lines up with it.
        Content = new BzFrame { Level = 1, Margin = new Thickness(BzFrame.InsetOf(2) - 1, 0), Padding = new Thickness(14 - 1, 6 - 1), Content = g };
    }
}

/// <summary>The room-type marker in the corner of the grid area (barracks) with its label.</summary>
public sealed class BzRoomMarker : Control
{
    private static readonly Geometry Icon = Geometry.Parse("M4 4 V20 M20 4 V20 M4 9 H20 M4 15 H20 M7 9 V7 H11 V9 M7 15 V13 H11 V15");

    protected override Size MeasureOverride(Size available) => new(56, 56);

    public override void Render(DrawingContext ctx)
    {
        var ink = this.ColorOf("Ink");
        ctx.DrawRectangle(new SolidColorBrush(this.ColorOf("Paper")), new Pen(new SolidColorBrush(this.ColorOf("Rubric")), 1.5), new Rect(0.75, 0.75, 54.5, 54.5));
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(this.ColorOf("Rubric"), 0.5), 1), new Rect(3.5, 3.5, 49, 49));
        using (ctx.PushTransform(Matrix.CreateScale(28 / 24.0, 28 / 24.0) * Matrix.CreateTranslation(14, 14)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(ink), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icon);
    }
}

/// <summary>The reaction prompt (ReactionPrompt board): a Level 2 frame in the Current state, who can react and with what, Pass (secondary) and Use (the one primary).</summary>
public sealed class BzReactionPrompt : UserControl
{
    public BzReactionPrompt(ReactionPromptModel m, ICombatActions? actions = null)
    {
        Width = 600;
        var title = new TextBlock { FontSize = 23, LineHeight = 28, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = ShellRes.Brush("Ink"), TextWrapping = TextWrapping.Wrap };
        title.Inlines!.Add(new Run(m.HeroName) { FontWeight = FontWeight.Bold });
        title.Inlines.Add(new Run(" can react: "));
        title.Inlines.Add(new Run(m.ReactionName) { FontWeight = FontWeight.Bold });

        var pass = new BzButton { Content = "Pass", Kind = ButtonKind.Secondary };
        var use = new BzButton { Content = $"Use {m.ReactionName}", Kind = ButtonKind.Primary };
        if (actions is not null)
        {
            pass.Click += (_, _) => actions.PassClicked();
            use.Click += (_, _) => actions.ReactClicked();
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Children = { pass, use } };

        var note = new TextBlock { Text = "One reaction per round", FontSize = 14, Foreground = ShellRes.Brush("InkSoft") };
        Hover.SetTip(note, "reaction.once");

        Content = new BzFrame
        {
            Level = 2, State = FrameState.Current, Padding = new Thickness(25, 23),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    PanelText.Caps("Reaction", "Rubric"),
                    title,
                    new TextBlock { Text = m.Situation, FontSize = 17, LineHeight = 24, FontStyle = FontStyle.Italic, TextWrapping = TextWrapping.Wrap, Foreground = ShellRes.Brush("InkSoft") },
                    buttons, note,
                },
            },
        };
    }
}

/// <summary>
/// The Combat screen in the Try 2 "Room" layout (design boards P2Room and P2Targeting): the tilted map fills the screen and the controls float over its edges: the turn order strip at the top,
/// the party at the left, the targeting prompt and the turn bar at the bottom, and the combat log docked on the right from top to bottom with the game mark, Menu and the room name.
/// Laid out at 1600 × 900; the shell hides its top bar and rail for it (<see cref="AppShell.SetImmersive"/>).
/// </summary>
public sealed class BzCombatScreen : UserControl
{
    public const double W = 1600, H = 900, MapWidth = 1240, DockWidth = W - MapWidth;
    /// <summary>The board draws a 12 tile room at 56 px; the 18 tile field (16 playable plus the wall ring) is drawn at 40 px so it fits between the party and the dock.</summary>
    public const double Tile = 40;
    private const double TurnBarTop = 722, PartyLeft = 18, PartyWidth = BzPartyPanel.PanelWidth;

    public BzCombatScreen(CombatScreenModel m, ICombatActions? actions = null, PartyRailModel? rail = null, Action? menu = null)
    {
        Model = m;
        Actions = actions;
        Width = W; Height = H;
        TurnBar = new BzTurnBar(m.TurnBar, actions, room: true) { Width = 1100 };
        Initiative = m.Initiative is null ? null : new BzInitiativeBar(m.Initiative, double.NaN);

        // the map: the tilted field, centred between the party and the dock and between the strip and the bar
        var grid = new BzCombatGrid { State = m.Grid, TileSize = Tile };
        if (actions is not null)
        {
            grid.SquarePressed += (c, r) => actions.TileClicked(c - 1, r - 1);
            grid.SquareHovered += sq => actions.TileHovered(sq is { } s ? s.Col - 1 : -1, sq is { } t ? t.Row - 1 : -1);
        }
        grid.Measure(Size.Infinity);
        double partyEdge = PartyLeft + PartyWidth;
        Canvas.SetLeft(grid, partyEdge + (MapWidth - partyEdge - grid.DesiredSize.Width) / 2);
        Canvas.SetTop(grid, (84 + TurnBarTop - 10 - grid.DesiredSize.Height) / 2 + 10);
        GridControl = grid;
        var map = new Border { Width = MapWidth, Height = H, ClipToBounds = true, Background = new SolidColorBrush(Color.Parse("#e8dbbb")), Child = new Canvas { Children = { grid } } };

        // the controls over the edges of the map
        var hud = new Canvas { Width = MapWidth, Height = H };
        void Place(Control c, double x, double y, double? width = null)
        {
            if (width is { } w) c.Width = w;
            Canvas.SetLeft(c, x); Canvas.SetTop(c, y);
            hud.Children.Add(c);
        }
        if (Initiative is not null)
        {
            var strip = new Grid { Width = MapWidth, Children = { Initiative } };
            Initiative.HorizontalAlignment = HorizontalAlignment.Center;
            Place(strip, 0, 14);
        }
        if (m.Notice is not null)
            Place(new TextBlock { Text = m.Notice, FontSize = 15, Foreground = ShellRes.Brush("Rubric"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }, (MapWidth - 600) / 2, 88, 600);
        if (rail is not null)
        {
            Place(new BzPartyPanel(rail), PartyLeft, 150);
        }
        Place(TurnBar, (MapWidth - 1100) / 2, TurnBarTop);
        _hud = hud;
        if (m.Targets is not null) { _targets = new BzTargetsPanel(m.Targets, actions); PlaceTargets(_targets); }

        var dock = Dock(m, menu);
        Canvas.SetLeft(dock, MapWidth);

        var root = new Canvas { Width = W, Height = H };
        root.Children.Add(map);
        root.Children.Add(hud);
        root.Children.Add(dock);
        if (m.Reaction is not null)
        {
            root.Children.Add(new Border
            {
                Width = W, Height = H,
                Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55),
                Child = new BzReactionPrompt(m.Reaction, actions) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
        }
        if (m.Result is not null)
        {
            var again = new BzButton { Content = m.Result.ButtonText, Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Center };
            if (actions is not null) again.Click += (_, _) => actions.NewFightClicked();
            root.Children.Add(new Border
            {
                Width = W, Height = H,
                Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55),
                Child = new BzFrame
                {
                    Level = 3, State = m.Result.Won ? FrameState.Normal : FrameState.Danger, Width = 520, Padding = new Thickness(19, 15),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Content = new StackPanel
                    {
                        Spacing = 14,
                        Children =
                        {
                            new TextBlock { Text = m.Result.Title, FontSize = 34, LineHeight = 40, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center,
                                FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = ShellRes.Brush(m.Result.Won ? "Ink" : "Rubric") },
                            new BzDivider { StyleKind = DividerStyle.Ornate, Width = 260, HorizontalAlignment = HorizontalAlignment.Center },
                            new TextBlock { Text = m.Result.Text, FontSize = 17, LineHeight = 24, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = ShellRes.Brush("InkSoft") },
                            again,
                        },
                    },
                },
            });
        }
        Content = root;
    }

    /// <summary>The right dock (board: 360 wide, top to bottom): game mark and Menu, the room name, then the combat log filling the rest.</summary>
    private static Control Dock(CombatScreenModel m, Action? menu)
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        var menuButton = new BzButton { Content = "Menu", Kind = ButtonKind.Ghost, Size = ButtonSize.Small, VerticalAlignment = VerticalAlignment.Center };
        if (menu is not null) menuButton.Click += (_, _) => menu();
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 12) };
        top.Children.Add(new TextBlock { Text = "Blaze", FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 22, LineHeight = 28, Foreground = ShellRes.Brush("Ink"), VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(menuButton, 1);
        top.Children.Add(menuButton);
        var room = new TextBlock { Text = m.RoomLabel, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 24, LineHeight = 30, Foreground = ShellRes.Brush("Ink"), Margin = new Thickness(0, 0, 0, 14) };

        var col = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        Grid.SetRow(room, 1);
        var log = new BzCombatLog(m.Log, DockWidth - 40, framed: false);
        Grid.SetRow(log, 2);
        col.Children.Add(top); col.Children.Add(room); col.Children.Add(log);
        return new Border
        {
            Width = DockWidth, Height = H, Padding = new Thickness(20, 16, 20, 14),
            Background = new SolidColorBrush(Color.Parse("#efe3c6")),
            BorderBrush = ShellRes.Brush("Ink"), BorderThickness = new Thickness(1, 0, 0, 0),
            BoxShadow = BoxShadows.Parse("inset 0 0 40 0 #40783E1E, -6 0 18 0 #593C2814"),
            Child = col,
        };
    }

    public CombatScreenModel Model { get; }
    public ICombatActions? Actions { get; }
    public BzTurnBar TurnBar { get; }
    public BzInitiativeBar? Initiative { get; }
    public BzCombatGrid GridControl { get; }

    private readonly Canvas _hud;
    private BzTargetsPanel? _targets;

    /// <summary>The prompt sits above the turn bar, centred over the map (board P2Targeting).</summary>
    private void PlaceTargets(BzTargetsPanel p)
    {
        Canvas.SetLeft(p, (MapWidth - p.Width) / 2);
        Canvas.SetTop(p, TurnBarTop - BzTargetsPanel.PanelHeight - 4);
        _hud.Children.Add(p);
    }

    /// <summary>Swaps the targets panel in place (the pointer resting on something out of reach changes its text without rebuilding the screen, which would reset the hover under the pointer). Does nothing when the screen has no panel.</summary>
    public void SetTargets(TargetsModel? m)
    {
        if (_targets is null || m is null) return;
        var i = _hud.Children.IndexOf(_targets);
        if (i < 0) return;
        _hud.Children.RemoveAt(i);
        _targets = new BzTargetsPanel(m, Actions);
        PlaceTargets(_targets);
    }
}
