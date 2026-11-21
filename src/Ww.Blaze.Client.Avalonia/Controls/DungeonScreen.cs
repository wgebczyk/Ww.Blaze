using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The Dungeon screen (DungeonIlluminated): the level map in a Level 2 frame; on the right the surge pool, the boss door progress, the
/// "you are here" panel (Current), the room-type legend (only the rules-backed types, D8) and the Spend surges and Leave level buttons.
/// </summary>
public sealed class BzDungeonScreen : UserControl
{
    public BzDungeonScreen(DungeonScreenModel m, IDungeonActions? actions = null)
    {
        Model = m;
        Actions = actions;

        var mapFrame = new BzFrame { Level = 2, Width = 810, Content = new BzDungeonMapPanel(m.Map) };
        MapPanel = (BzDungeonMapPanel)mapFrame.Content;
        if (actions is not null) MapPanel.Map.RoomClicked += actions.RoomClicked;

        // Surge pool.
        var poolHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        poolHead.Children.Add(CardUi.Text("Surge pool", 19, 23, CardUi.Res("Parchment"), FontWeight.Bold, title: true));
        poolHead.Children.Add(CardUi.Place(CardUi.Text($"{m.Surges.Left} of {m.Surges.Max} left", 19, 23, CardUi.Res("Parchment"), FontWeight.Bold), 1));
        var pool = new StackPanel
        {
            Children =
            {
                poolHead,
                new BzBar { Fraction = (double)m.Surges.Left / m.Surges.Max, Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 6), Fill = ShellRes.Brush("Green") },
                CardUi.Text(m.Surges.Note, 14, 20, CardUi.Res("Muted"), style: FontStyle.Italic),
            },
        };
        Hover.SetTip(pool, "dungeon.surges");

        // Boss door.
        var bossHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        bossHead.Children.Add(CardUi.Text("Boss door", 19, 23, CardUi.Res("Parchment"), FontWeight.Bold, title: true));
        var progress = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                CardUi.Text($"{m.BossDoor.Cleared} of {m.BossDoor.Needed} rooms cleared", 15, 20, CardUi.Res("Muted")),
                new BzPips { Total = m.BossDoor.Needed, Filled = Math.Min(m.BossDoor.Cleared, m.BossDoor.Needed), Shape = PipShape.Diamond, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        bossHead.Children.Add(CardUi.Place(progress, 1));
        var boss = new StackPanel { Children = { bossHead, new TextBlock { Text = m.BossDoor.Note, Margin = new Thickness(0, 4, 0, 0), Classes = { "voice" } } } };
        Hover.SetTip(boss, "dungeon.bossdoor");

        // You are here.
        var here = new StackPanel
        {
            Children =
            {
                CardUi.Text("YOU ARE HERE", 12, 15, CardUi.Res("Ember"), spacing: 0.96, title: true),
                CardUi.Text(m.HereTitle, 25, 29, CardUi.Res("Parchment"), FontWeight.Bold, title: true),
                CardUi.Text(m.HereText, 15, 21, CardUi.Res("Muted"), style: FontStyle.Italic, wrap: true),
            },
        };

        // Legend.
        var legend = new StackPanel { Children = { PanelText.Caps("Room types") } };
        legend.Children[0].Margin = new Thickness(0, 0, 0, 4);
        foreach (var row in m.Legend)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("92,*"), ColumnSpacing = 8 };
            g.Children.Add(CardUi.Text(row.Name, 14, 20, CardUi.Res("Parchment"), FontWeight.Bold));
            g.Children.Add(CardUi.Place(CardUi.Text(row.Text, 14, 20, CardUi.Res("Muted"), style: FontStyle.Italic), 1));
            legend.Children.Add(g);
        }

        // Buttons with notes under them.
        SpendButton = new BzButton { Content = "Spend surges", Kind = ButtonKind.Secondary, HorizontalAlignment = HorizontalAlignment.Stretch };
        LeaveButton = new BzButton { Content = m.LeaveArmed ? "Leave now" : "Leave level", Kind = ButtonKind.Ghost, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (actions is not null)
        {
            SpendButton.Click += (_, _) => actions.SpendSurgesToggled();
            LeaveButton.Click += (_, _) => actions.LeaveClicked();
        }
        Hover.SetTip(SpendButton, "dungeon.spend");
        Hover.SetTip(LeaveButton, "dungeon.leave");
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, Width = 420 };
        buttons.Children.Add(new StackPanel { Spacing = 4, Children = { SpendButton, CardUi.Text("Heal the party between fights.", 14, 20, CardUi.Res("Muted"), style: FontStyle.Italic) } });
        buttons.Children.Add(CardUi.Place(new StackPanel { Spacing = 4, Children = { LeaveButton, CardUi.Text(m.LeaveNote, 14, 20, CardUi.Res("Muted"), style: FontStyle.Italic, wrap: true) } }, 1));

        Control lower = m.SurgeHeroes is { } heroes ? Picker(heroes, actions) : new BzFrame { Level = 1, Width = 420, Padding = new Thickness(14, 8), Content = legend, HorizontalAlignment = HorizontalAlignment.Left };
        var right = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(0, 14, 22, 14), Width = 420,
            Children =
            {
                Panel2(pool, FrameState.Normal),
                Panel2(boss, FrameState.Normal),
                Panel2(here, FrameState.Current, new Thickness(16, 10)),
                lower,
                buttons,
            },
        };
        if (m.Notice is not null)
            right.Children.Add(CardUi.Text(m.Notice, 14, 20, CardUi.Res("Ember"), style: FontStyle.Italic, wrap: true));

        var body = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Padding = new Thickness(16, 14, 16, 0), Child = mapFrame }, right } };
        var root = new Grid();
        root.Children.Add(body);
        if (m.Over is { } over) root.Children.Add(OverPanel(over, actions));
        if (m.Gate is { } gate)
            root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#14110f"), 0.82), Child = new BzGateBoss(gate, actions) });
        Content = root;
    }

    /// <summary>The hero picker that replaces the legend while Spend surges is open: one row per hero with the HP and a Heal button.</summary>
    private Control Picker(IReadOnlyList<SurgeHeroModel> heroes, IDungeonActions? actions)
    {
        var list = new StackPanel { Spacing = 6, Children = { PanelText.Caps("Who gets a surge?") } };
        foreach (var h in heroes)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 10 };
            row.Children.Add(CardUi.Text(h.Name, 15, 20, CardUi.Res("Parchment"), FontWeight.Bold));
            row.Children.Add(CardUi.Place(CardUi.Text($"{h.Hp} / {h.MaxHp}{(h.Wounds > 0 ? $" · {h.Wounds} Wound{(h.Wounds > 1 ? "s" : "")}" : "")}", 14, 20, h.Hp <= 0 ? CardUi.Res("Red") : CardUi.Res("Muted")), 1));
            var heal = new BzButton { Content = h.Hp <= 0 ? "Revive" : "Heal", Kind = ButtonKind.Secondary, IsEnabled = h.CanHeal };
            if (h.Why is not null) Hover.SetTip(heal, h.Why);
            int id = h.Id;
            if (actions is not null) heal.Click += (_, _) => actions.SurgeHeroClicked(id);
            row.Children.Add(CardUi.Place(heal, 2));
            list.Children.Add(row);
        }
        return new BzFrame { Level = 1, Width = 420, Padding = new Thickness(14, 8), Content = list, HorizontalAlignment = HorizontalAlignment.Left };
    }

    private static Control OverPanel(LevelOverModel over, IDungeonActions? actions)
    {
        var button = new BzButton { Content = over.ButtonText, Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Center };
        if (actions is not null) button.Click += (_, _) => actions.ContinueClicked();
        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#14110f"), 0.78),
            Child = new Border
            {
                Width = 560, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Background = ShellRes.Brush("Panel"), BorderBrush = ShellRes.Brush(over.Good ? "Gold" : "Red"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10), Padding = new Thickness(28, 24),
                Child = new StackPanel
                {
                    Spacing = 14,
                    Children =
                    {
                        new TextBlock { Text = over.Title, FontSize = 34, LineHeight = 40, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = ShellRes.Brush(over.Good ? "Gold" : "Red") },
                        new TextBlock { Text = over.Text, FontSize = 17, LineHeight = 24, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = ShellRes.Brush("TextSoft") },
                        button,
                    },
                },
            },
        };
    }

    public DungeonScreenModel Model { get; }
    public IDungeonActions? Actions { get; }
    public BzDungeonMapPanel MapPanel { get; }
    public BzButton SpendButton { get; }
    public BzButton LeaveButton { get; }

    private static BzFrame Panel2(Control content, FrameState state, Thickness? padding = null) =>
        new() { Level = 2, State = state, Width = 420, Padding = padding ?? new Thickness(16, 10), Content = content, HorizontalAlignment = HorizontalAlignment.Left };
}
