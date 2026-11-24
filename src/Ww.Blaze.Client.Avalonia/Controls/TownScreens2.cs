using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

internal static class TownParts
{
    /// <summary>A rune: a diamond, solid when socketed, an outline when free (kit .rune).</summary>
    public static Control Rune(bool filled, string colour = "Lapis") => new BzPips
    {
        Total = 1, Filled = filled ? 1 : 0, Shape = PipShape.Diamond, FilledBrush = CardUi.Res(colour), VerticalAlignment = VerticalAlignment.Center,
    };

    public static Control Title(string text, string voice) => new StackPanel
    {
        Children = { CardUi.Text(text, 23, 27, null, FontWeight.Bold, title: true), CardUi.Text(voice, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) },
    };

    public static Control Heading(string text, string? note = null)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(CardUi.KitHeading(text));
        if (note is not null) g.Children.Add(CardUi.Place(CardUi.Text(note, 13, 17, CardUi.Res("InkSoft")).With(t => t.VerticalAlignment = VerticalAlignment.Bottom), 1));
        return g;
    }

    public static Control Cost(string value) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center,
        Children = { new BzPips { Total = 1, Filled = 1, Shape = PipShape.Diamond, FilledBrush = CardUi.Res("Lapis"), VerticalAlignment = VerticalAlignment.Center }, CardUi.Text(value, 16, 20, null, FontWeight.Bold) },
    };

    /// <summary>A row of the stash: rune, name and detail, a ghost button.</summary>
    public static Control StashRow(string name, string detail, string? button, string? note = null)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        g.Children.Add(Rune(true));
        g.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(detail, 13, 17, CardUi.Res("InkSoft")) } }, 1));
        if (button is not null) g.Children.Add(CardUi.Place(new BzButton { Content = button, Kind = button == "Socket" ? ButtonKind.Secondary : ButtonKind.Ghost, Size = ButtonSize.Small }, 2));
        if (note is not null) g.Children.Add(CardUi.Place(CardUi.Text(note, 12, 15, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true).With(t => { t.MaxWidth = 140; t.VerticalAlignment = VerticalAlignment.Center; }), 2));
        return new BzFrame { Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
    }
}

/// <summary>The route lines of the world map: a bright ink trail on the open road, faint dashed trails to locked dungeons, a river. <see cref="OpenTrails"/> has one flag per trail, town to the first dungeon first.</summary>
internal sealed class WorldRoutes : Control
{
    private static readonly string[] Trails =
    [
        "M120 300 Q250 210 340 180",
        "M340 180 Q470 225 560 330",
        "M560 330 Q510 385 420 500",
        "M420 500 Q570 500 680 560",
        "M680 560 Q745 345 770 190",
    ];

    public IReadOnlyList<bool> OpenTrails { get; init; } = [true, false, false, false, false];

    protected override Size MeasureOverride(Size available) => new(860, 660);

    public override void Render(DrawingContext ctx)
    {
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#2f4a7a"), 0.35), 6, lineCap: PenLineCap.Round), Geometry.Parse("M20 600 C120 560 180 620 260 590 S380 640 460 610"));
        for (int i = 0; i < Trails.Length; i++)
        {
            bool open = i < OpenTrails.Count && OpenTrails[i];
            var pen = open ? new Pen(CardUi.Res("Ink"), 3, lineCap: PenLineCap.Round) : new Pen(CardUi.Res("InkFaint"), 2, new DashStyle([3, 3], 0), PenLineCap.Round);
            ctx.DrawGeometry(null, pen, Geometry.Parse(Trails[i]));
        }
    }
}

/// <summary>What the player can do on the world map (M4.2). The control raises these and knows nothing else; the live presenter implements them.</summary>
public interface IWorldActions
{
    /// <summary>The primary button: enter the next level.</summary>
    void EnterLevelClicked();

    /// <summary>Go to town first (the town comes with M4.3).</summary>
    void TownClicked();

    /// <summary>The hero sheets (also the H key).</summary>
    void HeroSheetsClicked();
}

/// <summary>The world map (kit screen "World map"): a Level 2 map of medallions joined by trails, and the dungeon panel with progress, facts,
/// the Wounds warning and Enter level as the one primary. Built from a <see cref="WorldScreenModel"/>; the parameterless form shows the mock content.</summary>
public sealed class BzWorldMap : UserControl
{
    private static readonly (double X, double Y)[] Spots = [(120, 300), (340, 180), (560, 330), (420, 500), (680, 560), (770, 190)];
    private const string Castle = "M4 20 V9 H7 V6 H10 V9 H14 V6 H17 V9 H20 V20 Z M10 20 V14 H14 V20";
    private const string Peak = "M3 19 L9 7 L13 14 L16 10 L21 19 Z";

    public BzWorldMap() : this(MockWorld.Model, null) { }

    public BzWorldMap(WorldScreenModel m, IWorldActions? actions)
    {
        var canvas = new Canvas { Width = 860, Height = 660 };
        canvas.Children.Add(new WorldRoutes { OpenTrails = m.Nodes.Skip(1).Select(n => n.State != WorldNodeState.Locked).ToArray() });
        for (int i = 0; i < m.Nodes.Count && i < Spots.Length; i++)
        {
            var n = m.Nodes[i];
            bool current = n.State == WorldNodeState.Current, locked = n.State == WorldNodeState.Locked;
            var box = new StackPanel
            {
                Width = 160, Spacing = 4, Opacity = locked ? 0.7 : 1,
                Children =
                {
                    new BzMedallion { Diameter = 56, Icon = Geometry.Parse(i == 0 ? Castle : Peak), IconBrush = CardUi.Res(current ? "GiltInk" : "Ink"), HorizontalAlignment = HorizontalAlignment.Center },
                    CardUi.Text(n.Name, 16, 20, null, current ? FontWeight.Bold : FontWeight.Normal, title: true).WithCentered(),
                    CardUi.Text(n.Voice, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic).WithCentered(),
                },
            };
            Canvas.SetLeft(box, Spots[i].X - 80); Canvas.SetTop(box, Spots[i].Y - 28);
            canvas.Children.Add(box);
        }

        var legend = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(0, 6, 0, 0),
            Children = { CardUi.Text("Bright trail: open road", 13, 17, CardUi.Res("InkSoft")), CardUi.Text("Faint trail: locked until the final boss before it falls", 13, 17, CardUi.Res("InkSoft")) },
        };
        var map = new BzFrame { Level = 2, Width = 896, Padding = new Thickness(7, 6), Content = new StackPanel { Children = { canvas, legend } } };

        var p = m.Panel;
        var segs = new Grid { ColumnSpacing = 4 };
        for (var i = 0; i < p.Levels; i++)
        {
            segs.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            segs.Children.Add(CardUi.Place(new Border
            {
                Height = 8, BorderThickness = new Thickness(1),
                BorderBrush = CardUi.Res(i == p.Cleared ? "GiltInk" : "Ink"), Background = i < p.Cleared ? CardUi.Res("Verdigris") : Brushes.Transparent,
            }, i));
        }

        var stack = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                CardUi.Caps(p.Eyebrow),
                Parts.Title(p.Title, 30),
                new StackPanel { Spacing = 6, Children = { CardUi.Caps("Progress"), segs, CardUi.Text(p.ProgressText, 15, 20) } },
                new StackPanel { Children = { Parts.Kv("Rooms on this level", p.Rooms), Parts.Kv("Boss door opens after", p.BossDoor), Parts.Kv("Surge pool on entry", p.Pool), Parts.Kv("Loot if the level fails", "half kept") } },
                Patterns.Detail("Clear " + p.BossDoor + " to open the way to the boss. You may clear more rooms for loot, but every fight costs surges and risks Wounds. You keep half the loot of the rooms you cleared if the level fails; the boss reward is paid only for a boss you defeat. Essence follows the same rule."),
            },
        };
        if (p.Warning is { } warn)
            stack.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#9e2a1f"), 0.09), Padding = new Thickness(12, 8),
                Child = CardUi.Text(warn, 14, 19, null, wrap: true),
            });
        Enter = new BzButton { Content = p.EnterLabel, Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = p.CanEnter };
        Town = new BzButton { Content = "Go to town first", HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = p.CanGoToTown };
        if (actions is not null)
        {
            Enter.Click += (_, _) => actions.EnterLevelClicked();
            Town.Click += (_, _) => actions.TownClicked();
        }
        stack.Children.Add(Enter);
        stack.Children.Add(new StackPanel { Spacing = 4, Children = { Town, Patterns.Detail(p.TownText) } });
        Sheets = new BzButton { Content = "Hero sheets", Kind = ButtonKind.Ghost, HorizontalAlignment = HorizontalAlignment.Left };
        if (actions is not null) Sheets.Click += (_, _) => actions.HeroSheetsClicked();
        stack.Children.Add(Sheets);

        var details = new BzFrame { Level = 2, Padding = new Thickness(21, 17), Content = stack };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Margin = new Thickness(20, 16) };
        row.Children.Add(map);
        row.Children.Add(CardUi.Place(details, 1));
        Content = row;
    }

    public BzButton Enter { get; }
    public BzButton Town { get; }
    public BzButton Sheets { get; }
}

/// <summary>The Forge (kit screen "Town · Forge"): stash, the list of runes to forge by category, and the selected rune with its price
/// and Forge as the one primary. Mock content.</summary>
public sealed class BzForge : UserControl
{
    public BzForge()
    {
        var stash = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                TownParts.Title("Stash", "4 runes, not in a power"),
                TownParts.StashRow("Push II", "Movement, push 2 squares", "Break"), TownParts.StashRow("Heal I", "Healing, heals 5", "Break"),
                TownParts.StashRow("Guard", "Defense, +1 Armor Class", "Break"), TownParts.StashRow("Slowed", "Status, halves speed", "Break"),
                Patterns.Detail("Breaking a rune returns half of what it cost to forge (6 essence each here). A rune is frozen when forged: it never grows stronger."),
                CardUi.Text("Move a rune to a power on the hero sheet. Moving is free.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
            },
        };

        Control Item(string name, string sub, string cost, bool selected = false)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            g.Children.Add(TownParts.Rune(false));
            g.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(sub, 13, 17, CardUi.Res("InkSoft")) } }, 1));
            g.Children.Add(CardUi.Place(TownParts.Cost(cost), 2));
            return new BzFrame { Level = 1, State = selected ? FrameState.Current : FrameState.Normal, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
        }
        Control Group(string cap, params Control[] items)
        {
            var s = new StackPanel { Spacing = 6 };
            s.Children.Add(CardUi.Caps(cap));
            foreach (var i in items) s.Children.Add(i);
            return s;
        }
        var list = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                CardUi.Text("Forge a rune", 23, 27, null, FontWeight.Bold, title: true),
                Patterns.Tabs([("Shape runes", null), ("Defense runes", null)], 0),
                Group("Damage", Item("Ongoing II", "Ongoing 10, save ends", "36", selected: true)),
                Group("Status", Item("Slowed", "Speed halved", "12"), Item("Immobilized", "Cannot move", "12"), Item("Dazed", "Move or attack, not both", "24"), Item("Weakened", "Half damage", "24"), Item("Blinded", "−5 to attack", "36")),
                Group("Movement", Item("Push II", "Push 2 squares", "12"), Item("Pull", "Pull a square", "24")),
                Group("Healing", Item("Heal II", "Heals 10, encounter powers", "24")),
            },
        };

        var selectedPanel = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                CardUi.Caps("Selected"),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { TownParts.Rune(true), CardUi.Text("Ongoing II", 23, 27, null, FontWeight.Bold, title: true) } },
                CardUi.Text("Ongoing damage 10 every turn until the target saves.", 16, 22, wrap: true),
                CardUi.Text("The power hits 6 less and attacks at +2.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic),
                Parts.Rule(),
                new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Price", 18, 22, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text("36 essence", 22, 26, null, FontWeight.Bold), 1) } },
                Patterns.Detail("Price is a weight times the essence of a fair fight. Ongoing has weight 3. A tier II rune costs weight times 12; tier I weight times 4, tier III weight times 41. Slowed and Push have weight 1."),
                new StackPanel { Children = { Parts.Kv("You have", "86"), Parts.Kv("After forging", "50", total: true) } },
                Patterns.Detail("One rune per category in each power. Fits Withering Wave and Gravity Well."),
                new BzButton { Content = "Forge Ongoing II, 36 essence", Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch },
            },
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,340,*,376"), ColumnSpacing = 16, Margin = new Thickness(20, 16) };
        row.Children.Add(new BzTownNav(1));
        row.Children.Add(CardUi.Place(Patterns.Panel(stash, double.NaN), 1));
        row.Children.Add(CardUi.Place(Patterns.Panel(list, double.NaN), 2));
        row.Children.Add(CardUi.Place(Patterns.Panel(selectedPanel, double.NaN, FrameState.Current), 3));
        Content = row;
    }
}
