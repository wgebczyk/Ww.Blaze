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
        Text = text.ToUpperInvariant(), FontSize = 12, LineHeight = 16, FontWeight = FontWeight.Bold, LetterSpacing = 0.96,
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
            rows.Children.Add(new BzFrame { Level = 1, State = t.HasLineOfSight ? FrameState.Normal : FrameState.Locked, Width = 430, Padding = new Thickness(12, 5), Content = g, HorizontalAlignment = HorizontalAlignment.Left });
        }

        var cancel = new BzButton { Content = "Cancel", Kind = ButtonKind.Ghost };
        var confirm = new BzButton { Content = "Confirm", Kind = ButtonKind.Primary, IsEnabled = m.CanConfirm };
        if (actions is not null) { cancel.Click += (_, _) => actions.CancelClicked(); confirm.Click += (_, _) => actions.ConfirmClicked(); }
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, confirm },
        };

        Content = new BzFrame
        {
            Level = 2, State = FrameState.Current, Padding = new Thickness(16, 12),
            Content = new StackPanel { Children = { PanelText.Caps(m.Heading, "Ember"), rows, buttons } },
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
        divider.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("ChromeLine"), VerticalAlignment = VerticalAlignment.Center });
        var round = PanelText.Caps($"Round {m.Round}");
        Grid.SetColumn(round, 1);
        divider.Children.Add(round);
        var line2 = new Border { Height = 1, Background = ShellRes.Brush("ChromeLine"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(line2, 2);
        divider.Children.Add(line2);

        var rows = new StackPanel { Spacing = 6 };
        foreach (var r in m.Rows)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
            g.Children.Add(new TextBlock { Text = r.Text, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Parchment"), TextTrimming = TextTrimming.CharacterEllipsis });
            var res = new TextBlock
            {
                Text = r.Result, FontSize = 14, FontStyle = FontStyle.Italic, Foreground = ShellRes.Brush(ToneColour(r.Tone)), VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(res, 1);
            g.Children.Add(res);
            var row = new BzFrame { Level = 1, Width = 430, Padding = new Thickness(12, 5), Content = g, HorizontalAlignment = HorizontalAlignment.Left };
            Hover.SetTip(row, r.HoverId);
            rows.Children.Add(row);
        }

        Content = new BzFrame
        {
            Level = 2, Padding = new Thickness(16, 12),
            Content = new StackPanel { Children = { title, divider, rows } },
        };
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
    private static readonly (string Id, string Name, string Colour)[] Items =
    [
        ("key.wall", "Wall", "#6a5d4b"), ("key.door", "Door", "#e2b857"), ("key.rubble", "Rubble", "#8f8372"),
        ("key.reach", "Reach", "#5fb8cf"), ("key.area", "Area", "#e8833a"), ("key.hatched", "Hatched", "#b3a690"),
    ];

    public BzMapKey()
    {
        Width = 770;
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,*,*,*,*,*") };
        g.Children.Add(PanelText.Caps("Map key"));
        for (var i = 0; i < Items.Length; i++)
        {
            var (id, name, colour) = Items[i];
            var item = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
            item.Children.Add(new Border { Width = 12, Height = 12, Background = new SolidColorBrush(Color.Parse(colour)), VerticalAlignment = VerticalAlignment.Center });
            item.Children.Add(new TextBlock { Text = name, FontSize = 14, LineHeight = 18 });
            Hover.SetTip(item, id);
            Grid.SetColumn(item, i + 1);
            g.Children.Add(item);
        }
        Content = new BzFrame { Level = 1, Padding = new Thickness(14, 6), Content = g };
    }
}

/// <summary>The room-type marker in the corner of the grid area (barracks) with its label.</summary>
public sealed class BzRoomMarker : Control
{
    private static readonly Geometry Icon = Geometry.Parse("M4 4 V20 M20 4 V20 M4 9 H20 M4 15 H20 M7 9 V7 H11 V9 M7 15 V13 H11 V15");

    protected override Size MeasureOverride(Size available) => new(56, 56);

    public override void Render(DrawingContext ctx)
    {
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#3a1f1b")), new Pen(new SolidColorBrush(this.ColorOf("Red")), 3), new Rect(1.5, 1.5, 53, 53), 2, 2);
        using (ctx.PushTransform(Matrix.CreateScale(28 / 24.0, 28 / 24.0) * Matrix.CreateTranslation(14, 14)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#f0b3a9")), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icon);
        var sand = new SolidColorBrush(Color.Parse("#d2c3ab"));
        ctx.DrawRectangle(sand, null, new Rect(29, -6, 18, 6));
        ctx.DrawRectangle(sand, null, new Rect(10, 56, 18, 6));
        ctx.DrawRectangle(new SolidColorBrush(this.ColorOf("Ember")), null, new Rect(-6, 15, 6, 18));
    }
}

/// <summary>The reaction prompt (ReactionPrompt board, built as the canvas shows it today): who can react and with what, Pass and Use.</summary>
public sealed class BzReactionPrompt : UserControl
{
    public BzReactionPrompt(ReactionPromptModel m, ICombatActions? actions = null)
    {
        Width = 600;
        var title = new TextBlock { FontSize = 21, LineHeight = 28 };
        title.Inlines!.Add(new Run(m.HeroName) { FontWeight = FontWeight.Bold });
        title.Inlines.Add(new Run(" can react: "));
        title.Inlines.Add(new Run(m.ReactionName) { FontWeight = FontWeight.Bold });

        var pass = Button("Pass", 17, false);
        var use = Button($"Use {m.ReactionName}", 18, true);
        if (actions is not null)
        {
            pass.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) actions.PassClicked(); };
            use.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) actions.ReactClicked(); };
        }
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,2*"), ColumnSpacing = 12 };
        buttons.Children.Add(pass);
        Grid.SetColumn(use, 1);
        buttons.Children.Add(use);

        var note = new TextBlock { Text = "One reaction per round", FontSize = 14, Foreground = ShellRes.Brush("TextSoft") };
        Hover.SetTip(note, "reaction.once");

        Content = new Border
        {
            Background = ShellRes.Brush("Panel"), BorderBrush = ShellRes.Brush("Cyan"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20),
            Child = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    PanelText.Caps("Reaction", "Cyan"),
                    title,
                    new TextBlock { Text = m.Situation, FontSize = 17, LineHeight = 24, TextWrapping = TextWrapping.Wrap, Foreground = ShellRes.Brush("TextSoft") },
                    buttons, note,
                },
            },
        };
    }

    private static Border Button(string text, double size, bool primary) => new()
    {
        MinHeight = 52, CornerRadius = new CornerRadius(8), Focusable = true,
        Cursor = new Cursor(StandardCursorType.Hand),
        Background = primary ? ShellRes.Brush("Ember") : null,
        BorderBrush = primary ? null : ShellRes.Brush("Faint"), BorderThickness = new Thickness(primary ? 0 : 1),
        Child = new TextBlock
        {
            Text = text, FontSize = size, FontWeight = primary ? FontWeight.Bold : FontWeight.Normal,
            Foreground = ShellRes.Brush(primary ? "Ground" : "Text"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        },
    };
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
        field.Children.Add(SideLabel(m.RoomLabel, 4, 70, "TextSoft"));
        field.Children.Add(SideLabel("Entrance", 16, 258, "Ember"));
        GridControl = grid;

        var gridFrame = new BzFrame
        {
            Level = 2, Width = 780,
            Content = new Border { Width = 770, Height = 626, Background = ShellRes.Brush("FrameGap"), BorderBrush = ShellRes.Brush("Line"), BorderThickness = new Thickness(1), Child = field },
        };

        var left = new StackPanel { Spacing = 6, Children = { gridFrame, new BzMapKey() } };
        var right = new StackPanel { Spacing = 12 };
        if (m.Notice is not null) right.Children.Add(new TextBlock { Text = m.Notice, FontSize = 15, Foreground = ShellRes.Brush("Red"), TextWrapping = TextWrapping.Wrap, Width = 470 });
        if (m.Targets is not null) right.Children.Add(new BzTargetsPanel(m.Targets, actions));
        right.Children.Add(new BzCombatLog(m.Log));

        var cols = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, VerticalAlignment = VerticalAlignment.Top, Children = { left, right } };
        var body = new StackPanel { Margin = new Thickness(20, 4), Spacing = 6 };
        if (Initiative is not null) body.Children.Add(Initiative);
        body.Children.Add(cols);
        body.Children.Add(TurnBar);

        var root = new Grid();
        root.Children.Add(body);
        if (m.Reaction is not null)
        {
            root.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#14110f"), 0.7),
                Child = new BzReactionPrompt(m.Reaction, actions) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
        }
        if (m.Result is not null)
        {
            var again = new BzButton { Content = "New fight", Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Center };
            if (actions is not null) again.Click += (_, _) => actions.NewFightClicked();
            root.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#14110f"), 0.78),
                Child = new Border
                {
                    Width = 520, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Background = ShellRes.Brush("Panel"), BorderBrush = ShellRes.Brush(m.Result.Won ? "Gold" : "Red"), BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(10), Padding = new Thickness(28, 24),
                    Child = new StackPanel
                    {
                        Spacing = 14,
                        Children =
                        {
                            new TextBlock { Text = m.Result.Title, FontSize = 34, LineHeight = 40, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center,
                                FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = ShellRes.Brush(m.Result.Won ? "Gold" : "Red") },
                            new TextBlock { Text = m.Result.Text, FontSize = 17, LineHeight = 24, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = ShellRes.Brush("TextSoft") },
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

    private static Control SideLabel(string text, double x, double y, string colour)
    {
        var t = new TextBlock { Text = text, Width = 64, TextAlignment = TextAlignment.Center, FontSize = 13, LineHeight = 16, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush(colour), TextWrapping = TextWrapping.Wrap };
        Canvas.SetLeft(t, x); Canvas.SetTop(t, y);
        return t;
    }
}
