using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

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
                new TextBlock { Text = m.Eyebrow.ToUpperInvariant(), FontSize = 14, LineHeight = 18, FontWeight = FontWeight.Bold, LetterSpacing = 1.12, Foreground = ShellRes.Brush("Rubric") },
                CardUi.Text(m.Title, 42, 48, CardUi.Res("Ink"), FontWeight.Bold, title: true, wrap: true),
            },
        });
        var portrait = new BzPortrait { Size = 96, ClassBrush = ShellRes.Brush("Rubric"), VerticalAlignment = VerticalAlignment.Top };
        head.Children.Add(CardUi.Place(portrait, 1));

        // the facts share the text column's width, so they end at the rule line (UI review L2)
        var facts = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", m.Facts.Select(_ => "*"))), ColumnSpacing = 12, Width = 776, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
        foreach (var f in m.Facts)
        {
            var frame = new BzFrame
            {
                Level = 1, Padding = new Thickness(12, 8),
                Content = new StackPanel { Children = { CardUi.Text(f.Label, 13, 17, CardUi.Res("InkSoft")), CardUi.Text(f.Value, 19, 24, CardUi.Res("Ink"), FontWeight.Bold) } },
            };
            Hover.SetTip(frame, f.TipId);
            facts.Children.Add(CardUi.Place(frame, facts.Children.Count));
        }

        var strip = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        strip.Children.Add(Stat("Party HP", m.PartyHp, null, 0, HorizontalAlignment.Left));
        strip.Children.Add(Stat("Wounds", m.Wounds.ToString(), m.Wounds > 0 ? "Rubric" : null, 1, HorizontalAlignment.Center));
        strip.Children.Add(Stat("Surges left", m.SurgesLeft, null, 2, HorizontalAlignment.Right));
        var summary = new Border { Width = 776, Padding = new Thickness(4, 8), Child = strip, BorderBrush = ShellRes.Brush("Rule"), BorderThickness = new Thickness(0, 1), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
        Hover.SetTip(summary, "gate.party");

        SurgesButton = new BzButton { Content = "Spend surges first", Kind = ButtonKind.Secondary };
        LeaveButton = new BzButton { Content = m.LeaveArmed ? "Click again to leave" : Words.LeaveFloor, Kind = ButtonKind.Ghost };
        EnterButton = new BzButton { Content = "Enter the boss room", Kind = ButtonKind.Primary };
        Hover.SetTip(LeaveButton, "gate.leave");
        if (actions is not null)
        {
            SurgesButton.Click += (_, _) => actions.GateSurgesClicked();
            LeaveButton.Click += (_, _) => actions.GateLeaveClicked();
            EnterButton.Click += (_, _) => actions.GateEnterClicked();
        }
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { SurgesButton, EnterButton } };
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 20, 0, 0), Children = { LeaveButton, CardUi.Place(right, 2) } };

        var body = new StackPanel
        {
            Width = 776,
            Children =
            {
                head,
                Divider(),
                CardUi.Text(m.Warning, 19, 28, CardUi.Res("Ink"), wrap: true),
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
            Children = { CardUi.Text(label, 16, 22, CardUi.Res("InkSoft")), CardUi.Text(value, 16, 22, colour is null ? CardUi.Res("Ink") : CardUi.Res(colour), FontWeight.Bold) },
        };
        Grid.SetColumn(line, column);
        return line;
    }

    /// <summary>The kit divider: a rule either side of a rubric diamond.</summary>
    private static Control Divider() => new BzDivider { StyleKind = DividerStyle.Ornate, Margin = new Thickness(0, 12, 0, 8) };
}
