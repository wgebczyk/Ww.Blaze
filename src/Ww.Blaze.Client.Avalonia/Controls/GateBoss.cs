using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The gate-boss warning (GateBossIlluminated): a Level 3 frame in the Danger state over the dimmed Dungeon screen, shown before a final boss. A red eyebrow and the title with a placeholder
/// portrait, one warning line, three facts as Level 1 frames with tips, a strip with the party's HP (Wounds already taken off), Wounds and surges, and the buttons: Spend surges first,
/// Leave the level, and Enter the boss room as the one primary.
/// </summary>
public sealed class BzGateBoss : UserControl
{
    public BzGateBoss(GateBossModel m, IDungeonActions? actions = null)
    {
        Model = m;

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 20 };
        head.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = m.Eyebrow.ToUpperInvariant(), FontSize = 14, LineHeight = 18, FontWeight = FontWeight.Bold, LetterSpacing = 1.12, Foreground = ShellRes.Brush("Red") },
                CardUi.Text(m.Title, 42, 48, CardUi.Res("Parchment"), FontWeight.Bold, title: true, wrap: true),
            },
        });
        var portrait = new BzPortrait { Size = 96, ClassBrush = ShellRes.Brush("Red"), VerticalAlignment = VerticalAlignment.Top };
        head.Children.Add(CardUi.Place(portrait, 1));

        var facts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 16, 0, 0) };
        foreach (var f in m.Facts)
        {
            var frame = new BzFrame
            {
                Level = 1, Width = 250, Padding = new Thickness(12, 8),
                Content = new StackPanel { Children = { CardUi.Text(f.Label, 13, 17, CardUi.Res("Muted")), CardUi.Text(f.Value, 19, 24, CardUi.Res("Parchment"), FontWeight.Bold) } },
            };
            Hover.SetTip(frame, f.TipId);
            facts.Children.Add(frame);
        }

        var strip = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        strip.Children.Add(Stat("Party HP", m.PartyHp, null, 0, HorizontalAlignment.Left));
        strip.Children.Add(Stat("Wounds", m.Wounds.ToString(), m.Wounds > 0 ? "Red" : null, 1, HorizontalAlignment.Center));
        strip.Children.Add(Stat("Surges left", m.SurgesLeft, null, 2, HorizontalAlignment.Right));
        var summary = new BzFrame { Level = 1, Width = 776, Padding = new Thickness(14, 8), Content = strip, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
        Hover.SetTip(summary, "gate.party");

        SurgesButton = new BzButton { Content = "Spend surges first", Kind = ButtonKind.Secondary };
        LeaveButton = new BzButton { Content = m.LeaveArmed ? "Click again to leave" : "Leave the level", Kind = ButtonKind.Ghost };
        EnterButton = new BzButton { Content = "Enter the boss room", Kind = ButtonKind.Primary };
        Hover.SetTip(LeaveButton, "gate.leave");
        if (actions is not null)
        {
            SurgesButton.Click += (_, _) => actions.GateSurgesClicked();
            LeaveButton.Click += (_, _) => actions.GateLeaveClicked();
            EnterButton.Click += (_, _) => actions.GateEnterClicked();
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0), Children = { SurgesButton, LeaveButton, EnterButton } };

        var body = new StackPanel
        {
            Width = 776,
            Children =
            {
                head,
                Divider(),
                CardUi.Text(m.Warning, 19, 28, CardUi.Res("Parchment"), wrap: true),
                facts, summary, buttons,
            },
        };
        Content = new BzFrame { Level = 3, State = FrameState.Danger, Padding = new Thickness(40, 34, 40, 30), Content = body, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    public GateBossModel Model { get; }
    public BzButton SurgesButton { get; }
    public BzButton LeaveButton { get; }
    public BzButton EnterButton { get; }

    private static Control Stat(string label, string value, string? colour, int column, HorizontalAlignment align)
    {
        var line = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = align,
            Children = { CardUi.Text(label, 16, 22, CardUi.Res("Muted")), CardUi.Text(value, 16, 22, colour is null ? CardUi.Res("Parchment") : CardUi.Res(colour), FontWeight.Bold) },
        };
        Grid.SetColumn(line, column);
        return line;
    }

    /// <summary>A thin red rule with a diamond in the middle (the board's ornament).</summary>
    private static Control Divider()
    {
        var g = new Grid { Margin = new Thickness(0, 12, 0, 8), Height = 16, ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 8 };
        g.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Red"), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6 });
        var diamond = new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M7 0 L14 7 L7 14 L0 7 Z"), Fill = ShellRes.Brush("Red"), Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(diamond, 1);
        g.Children.Add(diamond);
        var right = new Border { Height = 1, Background = ShellRes.Brush("Red"), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6 };
        Grid.SetColumn(right, 2);
        g.Children.Add(right);
        return g;
    }
}
