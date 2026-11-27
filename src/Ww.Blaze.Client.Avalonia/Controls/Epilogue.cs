using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the epilogue screen draws: the server's snapshot and a notice.</summary>
public sealed record EpilogueModel(EpilogueSnapshot Snapshot, string? Notice, bool Busy);

/// <summary>What the epilogue screen's button does.</summary>
public interface IEpilogueActions
{
    void LeaveClicked();
}

/// <summary>
/// The epilogue (<c>EpilogueIlluminated</c>, plan M5.5): a placeholder until decision D14. The closing text is not written, the two ways on (keep exploring, a new run) are shown as undecided, and the journey numbers and the party
/// come from the save. The one real action is leaving for the world map, where every dungeon is open; a new run starts from the main menu.
/// </summary>
public sealed class BzEpilogueScreen : UserControl
{
    private static readonly string[] Tints = ["#a8801f", "#2f4a7a", "#3f6b4e", "#8a4a12"];

    public BzEpilogueScreen(EpilogueModel m, IEpilogueActions? actions)
    {
        var s = m.Snapshot;
        Control Choice(string name, string text) => new BzFrame
        {
            Level = 1, Padding = new Thickness(14, 12),
            Content = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text(name, 18, 22, null, FontWeight.Bold, title: true), CardUi.Place(Parts.Stamp("Undecided", true), 1) } },
                    CardUi.Text(text, 13, 17, CardUi.Res("InkSoft"), wrap: true),
                },
            },
        };
        var choices = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16 };
        choices.Children.Add(Choice("Keep exploring", "Return to the world map with the dungeons open. What changes in the world, if anything, is not decided."));
        choices.Children.Add(CardUi.Place(Choice("A new run", "Start again with a new party from the main menu. Whether anything carries over is not decided."), 1));

        var party = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", s.Party.Select(_ => "*"))), ColumnSpacing = 12 };
        for (var i = 0; i < s.Party.Count; i++)
        {
            var h = s.Party[i];
            string name = Live.CombatPresenter.DisplayName(h.Name).Split(' ').Last();
            party.Children.Add(CardUi.Place(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10,
                Children =
                {
                    Parts.Portrait(44, Tints[i % Tints.Length]),
                    new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(name, 17, 20, null, FontWeight.Bold, title: true), CardUi.Text($"{h.RaceName} {h.ClassName}, level {s.PartyLevel}", 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic) } },
                },
            }, i));
        }

        Leave = new BzButton { Content = "Back to the world map", Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0), IsEnabled = !m.Busy };
        if (actions is not null) Leave.Click += (_, _) => actions.LeaveClicked();
        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Children = { CardUi.Caps("Epilogue", 11, "Rubric"), Parts.Stamp("Not written"), Parts.Stamp("Placeholder") } },
                Parts.Title($"{s.Boss} falls", 46).WithCentered(),
                Parts.Body("[Closing scene. What the party does after the last boss. Text and art to be written.]", 18).WithCentered().Max(680),
                new BzDivider { StyleKind = DividerStyle.Ornate, Width = 360, HorizontalAlignment = HorizontalAlignment.Center },
                choices,
                CardUi.Caps("Your journey"),
                Parts.Journey(("Dungeons cleared", $"{s.DungeonsCleared} of {s.DungeonCount}"), ("Party level", s.PartyLevel.ToString()), ("Wounds taken", s.WoundsTaken.ToString()), ("Rooms cleared", s.RoomsCleared.ToString())),
                CardUi.Caps("The party"),
                party,
            },
        };
        if (m.Notice is { } notice) body.Children.Add(CardUi.Text(notice, 14, 19, CardUi.Res("Rubric"), wrap: true));
        body.Children.Add(Leave);
        Content = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 1040, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(35, 43, 35, 37), Content = body,
        };
    }

    public BzButton Leave { get; }
}
