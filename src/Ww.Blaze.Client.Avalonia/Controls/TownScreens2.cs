using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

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
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Background = Brushes.Transparent };   // the whole row carries a tip where it has one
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
        // the rune's text has the row's width; its button or note sits on a second line (P59, as the hero sheet's stash since M7.9)
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 6 };
        g.Children.Add(Rune(true));
        g.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(detail, 13, 17, CardUi.Res("InkSoft"), wrap: true) } }, 1));
        Control? tool = button is not null ? new BzButton { Content = button, Kind = button == "Socket" ? ButtonKind.Secondary : ButtonKind.Ghost, Size = ButtonSize.Small, HorizontalAlignment = HorizontalAlignment.Left }
            : note is not null ? CardUi.Text(note, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) : null;
        if (tool is not null) { Grid.SetRow(tool, 1); g.Children.Add(CardUi.Place(tool, 1)); }
        return new BzFrame { Level = 1, Margin = new Thickness(4, 0), Content = g };
    }
}

/// <summary>The route lines of the world map: a bright ink trail on the open road, faint dashed trails to locked dungeons. <see cref="OpenTrails"/> has one flag per trail, town to the first dungeon first.</summary>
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
        // no river: the grey line read as a leftover (UI review L4)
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

    /// <summary>Pick the level before (-1) or after (+1) the chosen one: cleared levels can be played again (M6.5).</summary>
    void LevelStepClicked(int step);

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
                Width = 200, Spacing = 4,   // a locked node fades its medallion and words, not the plaque, so no trail shows through
                Children =
                {
                    new BzMedallion { Diameter = 56, Icon = Geometry.Parse(i == 0 ? Castle : Peak), IconBrush = CardUi.Res(current ? "GiltInk" : "Ink"), HorizontalAlignment = HorizontalAlignment.Center, Opacity = locked ? 0.7 : 1 },
                    // the name sits on a paper plaque, so a trail passing under it never cuts the text (L4)
                    new Border
                    {
                        HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(6, 1, 6, 2), CornerRadius = new CornerRadius(3),
                        Background = CardUi.Res("Paper"),
                        Child = new StackPanel
                        {
                            Opacity = locked ? 0.7 : 1,
                            Children =
                            {
                                CardUi.Text(n.Name, 16, 20, null, current ? FontWeight.Bold : FontWeight.Normal, title: true).WithCentered(),
                                CardUi.Text(n.Voice, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic).WithCentered(),
                            },
                        },
                    },
                },
            };
            Canvas.SetLeft(box, Spots[i].X - 100); Canvas.SetTop(box, Spots[i].Y - 28);
            canvas.Children.Add(box);
            if (n.Xp is { } cut)
            {
                var icon = XpKit.WarningIcon(cut);
                Canvas.SetLeft(icon, Spots[i].X + 18); Canvas.SetTop(icon, Spots[i].Y - 40);
                canvas.Children.Add(icon);
            }
        }

        var legend = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(0, 6, 0, 0),
            Children = { CardUi.Text("Bright trail: open road", 13, 17, CardUi.Res("InkSoft")), CardUi.Text("Faint trail: locked until the final boss before it falls", 13, 17, CardUi.Res("InkSoft")) },
        };
        var map = new BzFrame { Level = 2, Width = 896, Padding = Space.Row, Content = new StackPanel { Children = { canvas, legend } } };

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
                new StackPanel { Spacing = 6, Children = { CardUi.Caps("Progress"), segs, CardUi.Text(p.ProgressText, 15, 20, wrap: true) } },
                new StackPanel
                {
                    Children =
                    {
                        Parts.Kv("Rooms on this floor", p.Rooms),
                        // the floor's rules are tips on the rows they explain, not a paragraph (V6)
                        Parts.Kv("Boss door opens after", p.BossDoor).With(r => ToolTip.SetTip(r, UiStrings.Get("world.bossdoor.tip"))),
                        Parts.Kv("Surge pool on entry", p.Pool),
                        Parts.Kv("Loot if the floor fails", "half kept").With(r => ToolTip.SetTip(r, UiStrings.Get("world.lootfails.tip"))),
                    },
                },
            },
        };
        var buttons = new StackPanel { Spacing = 12, Margin = new Thickness(0, 12, 0, 0) };   // the warnings and buttons stay in reach; the facts above scroll when they do not fit
        Enter = new BzButton { Content = p.EnterLabel, Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = p.CanEnter };
        Town = new BzButton { Content = "Go to town", HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = p.CanGoToTown };
        if (p.TownTip is { } townTip) ToolTip.SetTip(Town, townTip);
        if (actions is not null)
        {
            Enter.Click += (_, _) => actions.EnterLevelClicked();
            Town.Click += (_, _) => actions.TownClicked();
        }
        Earlier = new BzButton { Content = "‹ Earlier", Kind = ButtonKind.Ghost, IsEnabled = p.CanEarlier };
        Later = new BzButton { Content = "Later ›", Kind = ButtonKind.Ghost, IsEnabled = p.CanLater };
        if (actions is not null)
        {
            Earlier.Click += (_, _) => actions.LevelStepClicked(-1);
            Later.Click += (_, _) => actions.LevelStepClicked(1);
        }
        if (p.XpRate is { } rate)
        {
            var value = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { CardUi.Text(rate, 15, 20, null, FontWeight.Bold) } };
            if (p.Xp is { } cut) value.Children.Insert(0, XpKit.Coin(cut.Icon, 18));
            value.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { CardUi.Text("XP rate", 15, 20, CardUi.Res("InkSoft")), CardUi.Place(value, 1) } });
        }
        if (p.Xp is { } xp)
        {
            var lines = new StackPanel { Spacing = 2 };
            foreach (var same in xp.Cuts.GroupBy(c => (c.Rate, c.Percent)))   // heroes cut alike share a line, so a whole party reads as one
                lines.Children.Add(CardUi.Text($"{string.Join(", ", same.Select(c => c.Name))}: {XpKit.Why(same.Key.Rate)} for this floor. Their kills give about {same.Key.Percent}% XP.", 14, 19, wrap: true));
            lines.Children.Add(CardUi.Text("You can still enter.", 14, 19, CardUi.Res("InkSoft"), style: FontStyle.Italic));
            buttons.Children.Add(new Border { Padding = new Thickness(12, 8), BorderThickness = new Thickness(1), BorderBrush = CardUi.Hex(XpKit.GiltInk), Background = new SolidColorBrush(Palette.Gilt, 0.08), Child = lines });
        }
        if (p.Warning is { } warn)
            buttons.Children.Add(new Border
            {
                Background = new SolidColorBrush(Palette.Rubric, 0.09), Padding = new Thickness(12, 8),
                Child = CardUi.Text(warn, 14, 19, null, wrap: true),
            });
        if (p.LevelChoice is { } choice)   // no board for this yet: a plain stepper over Enter
            buttons.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10,
                Children = { Earlier, new Border { VerticalAlignment = VerticalAlignment.Center, Child = CardUi.Text(choice, 15, 20, null, FontWeight.Bold) }, Later },
            });
        buttons.Children.Add(Enter);
        var other = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { Town } };
        Sheets = new BzButton { Content = "Hero sheets", Kind = ButtonKind.Ghost, HorizontalAlignment = HorizontalAlignment.Left };
        if (actions is not null) Sheets.Click += (_, _) => actions.HeroSheetsClicked();
        Sheets.HorizontalAlignment = HorizontalAlignment.Right;
        other.Children.Add(CardUi.Place(Sheets, 1));
        buttons.Children.Add(new StackPanel { Spacing = 4, Children = { other, Patterns.Detail(p.TownText) } });

        var facts = new ScrollViewer { HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = stack };
        DockPanel.SetDock(buttons, Dock.Bottom);
        var details = new BzFrame { Level = 2, Content = new DockPanel { Children = { buttons, facts } } };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Margin = new Thickness(20, 16) };
        row.Children.Add(map);
        row.Children.Add(CardUi.Place(details, 1));
        Content = row;
    }

    public BzButton Enter { get; }
    public BzButton Earlier { get; }
    public BzButton Later { get; }
    public BzButton Town { get; }
    public BzButton Sheets { get; }
}

/// <summary>What the forge's buttons do (plan M4.7). The town navigation on the left is the town's own (<see cref="ITownActions"/>).</summary>
public interface IForgeActions : ITownActions
{
    /// <summary>Shape runes (0) or defense runes (1).</summary>
    void TabPicked(int tab);

    /// <summary>Tier I, II or III (1 to 3): the price and text of the list follow it.</summary>
    void TierPicked(int tier);

    /// <summary>A rune on the list.</summary>
    void ItemPicked(string def);

    /// <summary>The primary button: forges the selected rune at the chosen tier.</summary>
    void ForgeConfirmed();

    /// <summary>Break on a stash row.</summary>
    void BreakClicked(int serial);
}

/// <summary>The Forge and the stash (kit screen "Town · Forge"): stash, the list of runes to forge by category, and the selected rune with its price
/// and Forge as the one primary. Built from a <see cref="ForgeModel"/>; the parameterless form shows the mock content.</summary>
public sealed class BzForge : UserControl
{
    public BzForge() : this(MockForge.Model(), null, 1) { }

    public BzForge(ForgeModel m, IForgeActions? actions, int current = 1)
    {
        Control Clickable(Control c, Action? click)
        {
            if (actions is not null && click is not null) { c.Cursor = new Cursor(StandardCursorType.Hand); c.PointerPressed += (_, _) => click(); }
            return c;
        }

        var stash = new StackPanel { Spacing = 8 };
        stash.Children.Add(TownParts.Title("Stash", m.StashVoice));
        foreach (var r in m.Stash)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 4 };   // Break on its own line (P59)
            row.Children.Add(TownParts.Rune(true));
            row.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(r.Name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(r.Detail, 13, 17, CardUi.Res("InkSoft"), wrap: true) } }, 1));
            var b = new BzButton { Content = "Break", Kind = ButtonKind.Ghost, Size = ButtonSize.Small, HorizontalAlignment = HorizontalAlignment.Left };
            if (actions is not null) { int serial = r.Serial; b.Click += (_, _) => actions.BreakClicked(serial); }
            BreakButtons.Add(b);
            Grid.SetRow(b, 1);
            row.Children.Add(CardUi.Place(b, 1));
            stash.Children.Add(new BzFrame { Level = 1, Margin = new Thickness(4, 0), Content = row });
        }
        if (m.Stash.Count == 0) stash.Children.Add(CardUi.Text("The stash is empty. Runes you forge, or take out of a socket, wait here.", 14, 19, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));
        stash.Children.Add(Patterns.Detail(m.StashNote));
        stash.Children.Add(CardUi.Text("Move a rune to a power on the hero sheet. Moving is free.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));

        Control Item(ForgeItemModel it)
        {
            // the price sits beside the name, so the detail has the tile's whole width below them (P59)
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 10 };
            g.Children.Add(TownParts.Rune(false).With(r => r.VerticalAlignment = VerticalAlignment.Center));
            g.Children.Add(CardUi.Place(CardUi.Text(it.Name, 16, 20, null, FontWeight.Bold, title: true), 1));
            g.Children.Add(CardUi.Place(TownParts.Cost(it.Cost).With(c => c.VerticalAlignment = VerticalAlignment.Center), 2));
            var sub = CardUi.Text(it.Sub, 13, 17, CardUi.Res("InkSoft"), wrap: true);   // wraps rather than cuts (L1)
            Grid.SetRow(sub, 1); Grid.SetColumnSpan(sub, 2);
            g.Children.Add(CardUi.Place(sub, 1));
            var frame = new BzFrame { Level = 1, State = it.Selected ? FrameState.Current : FrameState.Normal, Margin = new Thickness(4, 0), Content = g };
            string def = it.Def;
            Items.Add(frame);
            return Clickable(frame, () => actions!.ItemPicked(def));
        }

        // kit .tabs for the rune kind (one panel, two views), kit .seg for the tier (one of three values): the same controls as new hero and level up
        Control Tabs() => Patterns.Tabs([("Shape runes", null), ("Defense runes", null)], m.Tab, actions is null ? null : i => actions.TabPicked(i));

        Control Tiers() => new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12,
            Children = { CardUi.Caps("Tier").With(x => x.VerticalAlignment = VerticalAlignment.Center), Patterns.Seg(["Tier I", "Tier II", "Tier III"], m.Tier - 1, actions is null ? null : i => actions.TierPicked(i + 1)) },
        };

        var list = new StackPanel { Spacing = 10 };
        list.Children.Add(CardUi.Text("Forge a rune", 23, 27, null, FontWeight.Bold, title: true));
        list.Children.Add(Tabs());
        list.Children.Add(Tiers());
        // two columns of categories, as on the board: Damage | Status, Movement | Healing, ...
        var groups = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16, RowSpacing = 12, Margin = new Thickness(0, 0, 8, 0) };
        for (var gi = 0; gi < m.Groups.Count; gi++)
        {
            var g = m.Groups[gi];
            var s = new StackPanel { Spacing = 6 };
            s.Children.Add(CardUi.Caps(g.Caption));
            foreach (var i in g.Items) s.Children.Add(Item(i));
            if (gi % 2 == 0) groups.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(s, gi / 2);
            Grid.SetColumn(s, gi % 2);
            groups.Children.Add(s);
        }
        // the heading, tabs and tiers stay put; the runes scroll under them instead of running off the window
        var listBox = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 10 };
        listBox.Children.Add(list);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = groups };
        Grid.SetRow(scroll, 1);
        listBox.Children.Add(scroll);

        Forge = new BzButton { Content = m.ForgeText, Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = m.CanForge };
        if (!m.CanForge && m.WhyNot is { } why) ToolTip.SetTip(Forge, why);
        if (actions is not null) Forge.Click += (_, _) => actions.ForgeConfirmed();
        var selected = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                CardUi.Caps("Selected"),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { TownParts.Rune(true), CardUi.Text(m.SelectedName, 23, 27, null, FontWeight.Bold, title: true) } },
                CardUi.Text(m.SelectedText, 16, 22, wrap: true),
                CardUi.Text(m.SelectedNote, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
                Parts.Rule(),
                // the price and what you have; the formula is the price's tip, and "After forging" shows only when the party can pay (V14)
                new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Background = Brushes.Transparent, Children = { CardUi.Text("Price", 16, 20, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text(m.PriceValue, 23, 27, null, FontWeight.Bold), 1) } }
                    .With(g => ToolTip.SetTip(g, m.PriceText)),
                new StackPanel { Children = { Parts.Kv("You have", m.Have) } }.With(s => { if (m.After is not ("" or "—")) s.Children.Add(Parts.Kv("After forging", m.After, total: true)); }),
                Patterns.Detail(m.FitNote),
                Forge,
            },
        };
        selected.Children.Remove(Forge);   // the button is docked at the bottom of the panel instead
        if (m.Notice is { } notice) selected.Children.Add(CardUi.Text(notice, 13, 17, CardUi.Res("Rubric"), wrap: true));
        else if (!m.CanForge && m.WhyNot is { } reason) selected.Children.Add(CardUi.Text(reason, 13, 17, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));

        var row2 = new Grid { ColumnDefinitions = new ColumnDefinitions(m.ForgeOpen ? "340,*,376" : "340,*"), ColumnSpacing = 16 };
        Nav = new BzTownNav(current, actions, 0, 1, 2, 3);
        row2.Children.Add(Patterns.Panel(stash, double.NaN));
        if (m.ForgeOpen)
        {
            row2.Children.Add(CardUi.Place(Patterns.Panel(listBox, double.NaN), 1));
            row2.Children.Add(CardUi.Place(Patterns.Panel(BzTownNav.Docked(selected, Forge), double.NaN, FrameState.Current), 2));
        }
        else
        {
            // the stash is open before the forge: no runes are made until its quest is done
            Items.Clear();   // the list was built above but is not on the screen
            var shut = new StackPanel { Spacing = 10, Children = { CardUi.Text("The forge is shut", 23, 27, null, FontWeight.Bold, title: true), CardUi.Text("Runes cannot be made until the forge is open. Its quest is taken in the town.", 16, 22, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) } };
            row2.Children.Add(CardUi.Place(Patterns.Panel(shut, double.NaN, FrameState.Locked), 1));
        }
        Content = BzTownNav.Frame(Nav, row2);
    }

    public BzTownNav? Nav { get; }
    public BzButton Forge { get; }
    public List<BzButton> BreakButtons { get; } = [];
    public List<BzFrame> Items { get; } = [];
}
