using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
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

/// <summary>The targeting panel: a Current Level 2 frame with the creatures in the area, Cancel, and Confirm as the one primary.</summary>
public sealed class BzTargetsPanel : UserControl
{
    public BzTargetsPanel(TargetsModel m, ICombatActions? actions = null)
    {
        Width = 470;
        var rows = new StackPanel { Spacing = 6, Margin = new Thickness(0, 6, 0, 10) };
        foreach (var t in m.Rows)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            g.Children.Add(new TextBlock { Text = t.Name, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush(t.HasLineOfSight ? "Parchment" : "Dim") });
            var right = new TextBlock { Text = t.Text, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush(t.HasLineOfSight ? "Green" : "Dim"), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            rows.Children.Add(new BzFrame { Level = 1, State = t.HasLineOfSight ? FrameState.Normal : FrameState.Locked, Padding = new Thickness(12, 5), Content = g }); // fills the panel: a fixed width would overflow now that every frame reserves its outset
        }

        var cancel = new BzButton { Content = "Cancel", Kind = ButtonKind.Ghost };
        var confirm = new BzButton { Content = m.ConfirmText, Kind = ButtonKind.Primary, IsEnabled = m.CanConfirm };
        if (actions is not null) { cancel.Click += (_, _) => actions.CancelClicked(); confirm.Click += (_, _) => actions.ConfirmClicked(); }
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, confirm },
        };

        Content = new BzFrame
        {
            Level = 2, State = FrameState.Current, Padding = new Thickness(16, 12),
            Content = new StackPanel { Children = { PanelText.Caps(m.Heading, "Rubric"), rows, buttons } },
        };
    }
}

/// <summary>The combat log: Level 1 rows, the dice in the tip and the consequence in the long hover (ids on each row).</summary>
public sealed class BzCombatLog : UserControl
{
    public BzCombatLog(CombatLogModel m)
    {
        Width = 470;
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

        Content = new BzFrame
        {
            Level = 2, Padding = new Thickness(16, 12),
            Content = new StackPanel { Children = { title, rows } },
        };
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
/// The Combat screen (CombatIlluminated): round and turn bar on top; the grid in a Level 2 frame with the map key under it;
/// the targeting panel and the combat log on the right. Sits in the shell's screen host (1312 × 836).
/// </summary>
public sealed class BzCombatScreen : UserControl
{
    public BzCombatScreen(CombatScreenModel m, ICombatActions? actions = null)
    {
        Model = m;
        Actions = actions;
        // CombatIlluminated: the turn order bar on top, the field and the panels in the middle, the turn bar at the bottom.
        TurnBar = new BzTurnBar(m.TurnBar, actions) { Width = BzInitiativeBar.BarWidth };
        Initiative = m.Initiative is null ? null : new BzInitiativeBar(m.Initiative);

        // Grid area: the board's 770 × 626 field, grid at (96, 24) so the room-type marker and the Entrance label fit at its sides.
        var field = new Canvas { Width = 768, Height = 624 };
        var grid = new BzCombatGrid { State = m.Grid, TileSize = 32 };
        if (actions is not null)
        {
            grid.SquarePressed += (c, r) => actions.TileClicked(c - 1, r - 1);
            grid.SquareHovered += sq => actions.TileHovered(sq is { } s ? s.Col - 1 : -1, sq is { } t ? t.Row - 1 : -1);
        }
        Canvas.SetLeft(grid, 96); Canvas.SetTop(grid, 24);
        var marker = new BzRoomMarker();
        Canvas.SetLeft(marker, 8); Canvas.SetTop(marker, 8);
        field.Children.Add(grid);
        field.Children.Add(marker);
        field.Children.Add(SideLabel(m.RoomLabel, 4, 70, "InkSoft"));
        field.Children.Add(SideLabel("Entrance", 16, 258, "GiltInk"));
        GridControl = grid;

        var gridFrame = new BzFrame
        {
            Level = 2, Width = 780,
            Content = new Border { Width = 770, Height = 626, Background = Brushes.Transparent, Child = field },
        };

        var right = new StackPanel { Spacing = 10 };
        if (m.Notice is not null) right.Children.Add(new TextBlock { Text = m.Notice, FontSize = 15, Foreground = ShellRes.Brush("Rubric"), TextWrapping = TextWrapping.Wrap, Width = 470 });
        _right = right;
        if (m.Targets is not null) right.Children.Add(_targets = new BzTargetsPanel(m.Targets, actions));
        right.Children.Add(new BzCombatLog(m.Log));
        right.Children.Add(new BzMapKey());

        var cols = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, VerticalAlignment = VerticalAlignment.Top, Children = { gridFrame, right } };
        var body = new StackPanel { Margin = new Thickness(20, 0), Spacing = 6 };
        if (Initiative is not null) body.Children.Add(Initiative);
        body.Children.Add(cols);
        body.Children.Add(TurnBar);

        var root = new Grid();
        root.Children.Add(body);
        if (m.Reaction is not null)
        {
            root.Children.Add(new Border
            {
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

    public CombatScreenModel Model { get; }
    public ICombatActions? Actions { get; }
    public BzTurnBar TurnBar { get; }
    public BzInitiativeBar? Initiative { get; }
    public BzCombatGrid GridControl { get; }

    private readonly StackPanel _right;
    private BzTargetsPanel? _targets;

    /// <summary>Swaps the targets panel in place (the pointer resting on something out of reach changes its text without rebuilding the screen, which would reset the hover under the pointer). Does nothing when the screen has no panel.</summary>
    public void SetTargets(TargetsModel? m)
    {
        if (_targets is null || m is null) return;
        var i = _right.Children.IndexOf(_targets);
        if (i < 0) return;
        _right.Children[i] = _targets = new BzTargetsPanel(m, Actions);
    }

    private static Control SideLabel(string text, double x, double y, string colour)
    {
        var t = new TextBlock { Text = text, Width = 64, TextAlignment = TextAlignment.Center, FontSize = 13, LineHeight = 16, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush(colour), TextWrapping = TextWrapping.Wrap };
        Canvas.SetLeft(t, x); Canvas.SetTop(t, y);
        return t;
    }
}
