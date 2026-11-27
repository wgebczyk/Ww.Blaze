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
                new BzBar { Fraction = (double)m.Surges.Left / m.Surges.Max, Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 6), Fill = ShellRes.Brush("Lapis") },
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
                new BzPips { Total = m.BossDoor.Needed, Filled = Math.Min(m.BossDoor.Cleared, m.BossDoor.Needed), Shape = PipShape.Diamond, VerticalAlignment = VerticalAlignment.Center },
                CardUi.Text($"{m.BossDoor.Cleared} of {m.BossDoor.Needed} rooms cleared", 15, 20, CardUi.Res("Muted")),
            },
        };
        bool open = m.BossDoor.Cleared >= m.BossDoor.Needed;
        bossHead.Children.Add(CardUi.Place(CardUi.Icon(open ? "M7 11 V8 A5 5 0 0 1 16.5 6 M5 11 H19 V20 H5 Z" : "M8 11 V8 A4 4 0 0 1 16 8 V11 M5 11 H19 V20 H5 Z", 18, CardUi.Res(open ? "Verdigris" : "Rubric"), 1.7).With(i => i.VerticalAlignment = VerticalAlignment.Center), 1));
        var boss = new StackPanel { Spacing = 3, Children = { bossHead, progress, new TextBlock { Text = m.BossDoor.Note, Margin = new Thickness(0, 2, 0, 0), Classes = { "voice" } } } };
        Hover.SetTip(boss, "dungeon.bossdoor");

        // You are here: a medal with the room's icon beside the name (Parchment kit "Dungeon").
        var hereKind = m.Map.Map.Rooms.FirstOrDefault(r => r.HasParty)?.Kind ?? RoomKind.Normal;
        var medal = new Grid
        {
            Width = 44, Height = 44, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new global::Avalonia.Controls.Shapes.Ellipse { Stroke = CardUi.Res("Ink"), StrokeThickness = 1.2, Margin = new Thickness(1) },
                new global::Avalonia.Controls.Shapes.Ellipse { Stroke = CardUi.Res("InkFaint"), StrokeThickness = 0.8, Margin = new Thickness(5) },
                CardUi.Icon(BzDungeonMap.IconPathFor(hereKind), 22, CardUi.Res("Ink"), 1.8).WithCentered(),
            },
        };
        var hereHead = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { medal, CardUi.Text(m.HereTitle, 25, 29, CardUi.Res("Parchment"), FontWeight.Bold, title: true).With(t => t.VerticalAlignment = VerticalAlignment.Center) } };
        var here = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                CardUi.Text("YOU ARE HERE", 12, 15, CardUi.Res("Rubric"), spacing: 0.96, title: true),
                hereHead,
                CardUi.Text(m.HereText, 15, 21, CardUi.Res("Muted"), style: FontStyle.Italic, wrap: true),
            },
        };

        // Legend.
        var legend = new StackPanel { Children = { PanelText.Caps("Room types") } };
        legend.Children[0].Margin = new Thickness(0, 0, 0, 4);
        RoomKind[] kinds = [RoomKind.Start, RoomKind.Easy, RoomKind.Normal, RoomKind.Hard, RoomKind.Boss];
        for (var i = 0; i < m.Legend.Count; i++)
        {
            var row = m.Legend[i];
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("24,92,*"), ColumnSpacing = 8 };
            if (i < kinds.Length) g.Children.Add(CardUi.Icon(BzDungeonMap.IconPathFor(kinds[i]), 16, CardUi.Res(kinds[i] == RoomKind.Boss ? "Rubric" : "Ink"), 1.7).With(c => c.VerticalAlignment = VerticalAlignment.Center));
            g.Children.Add(CardUi.Place(CardUi.Text(row.Name, 14, 20, CardUi.Res("Parchment"), FontWeight.Bold), 1));
            g.Children.Add(CardUi.Place(CardUi.Text(row.Text, 14, 20, CardUi.Res("Muted"), style: FontStyle.Italic), 2));
            legend.Children.Add(g);
        }

        // Buttons with notes under them.
        SpendButton = new BzButton { Content = "Spend surges", Kind = ButtonKind.Secondary, OnTable = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        LeaveButton = new BzButton { Content = m.LeaveArmed ? "Leave now" : "Leave level", Kind = ButtonKind.Ghost, OnTable = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (actions is not null)
        {
            SpendButton.Click += (_, _) => actions.SpendSurgesToggled();
            LeaveButton.Click += (_, _) => actions.LeaveClicked();
        }
        Hover.SetTip(SpendButton, "dungeon.spend");
        Hover.SetTip(LeaveButton, "dungeon.leave");
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, Width = 420 };
        buttons.Children.Add(new StackPanel { Spacing = 4, Children = { SpendButton, CardUi.Text("Heal the party between fights.", 14, 20, CardUi.Res("TableMuted"), style: FontStyle.Italic) } });
        buttons.Children.Add(CardUi.Place(new StackPanel { Spacing = 4, Children = { LeaveButton, CardUi.Text(m.LeaveNote, 14, 20, CardUi.Res("TableMuted"), style: FontStyle.Italic, wrap: true) } }, 1));

        Control lower = m.SurgeHeroes is { } heroes ? Picker(heroes, actions) : new BzFrame { Level = 1, Width = 420, Padding = new Thickness(14, 8), Content = legend, HorizontalAlignment = HorizontalAlignment.Left };
        var right = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(0, 14, 22, 14), Width = 420,
            Children =
            {
                Panel2(here, FrameState.Current, new Thickness(16, 10)),
                Panel2(pool, FrameState.Normal),
                Panel2(boss, FrameState.Normal),
                lower,
                buttons,
            },
        };
        if (m.Notice is not null)
            right.Children.Add(CardUi.Text(m.Notice, 14, 20, CardUi.Res("GiltBright"), style: FontStyle.Italic, wrap: true));

        var body = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Padding = new Thickness(16, 14, 16, 0), Child = mapFrame }, right } };
        var root = new Grid();
        root.Children.Add(body);
        if (m.Gate is { } gate)
            root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = new BzGateBoss(gate, actions) });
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

    public DungeonScreenModel Model { get; }
    public IDungeonActions? Actions { get; }
    public BzDungeonMapPanel MapPanel { get; }
    public BzButton SpendButton { get; }
    public BzButton LeaveButton { get; }

    private static BzFrame Panel2(Control content, FrameState state, Thickness? padding = null) =>
        new() { Level = 2, State = state, Width = 420, Padding = padding ?? new Thickness(16, 10), Content = content, HorizontalAlignment = HorizontalAlignment.Left };
}
