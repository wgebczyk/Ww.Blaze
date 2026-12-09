using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Kit patterns used by the creation and town screens: numbered step headers, choice cards, tabs, segmented toggles.</summary>
internal static class Patterns
{
    /// <summary>A numbered medallion (kit .medal with a number) and the title and voice of a step.</summary>
    public static Control StepHeader(int n, string title, string voice, bool current = false, double medal = 44)
    {
        var m = new Grid
        {
            Width = medal, Height = medal, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new BzMedallion { Diameter = medal },
                CardUi.Text(n.ToString(), 20, 24, null, FontWeight.Bold, title: true).WithCentered(),
            },
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12,
            Children =
            {
                m,
                new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(title, 21, 24, null, FontWeight.Bold, title: true), CardUi.Text(voice, 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic) } },
            },
        };
    }

    /// <summary>Kit .choice: pick one of several. Selected is the Current Level 1 frame, disabled the Locked one.</summary>
    public static Control Choice(string name, string? note = null, string? sub = null, bool selected = false, bool disabled = false, (string Text, TagKind Kind)? chip = null, Action? onClick = null)
    {
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true));
        if (note is not null) top.Children.Add(CardUi.Place(CardUi.Text(note, 13, 17, CardUi.Res("InkSoft")), 1));
        if (chip is { } c) top.Children.Add(CardUi.Place(CardUi.Chip(c.Text, c.Kind), 1));
        var col = new StackPanel { Spacing = 1, Children = { top } };
        if (sub is not null) col.Children.Add(CardUi.Text(sub, 13, 17, CardUi.Res("InkSoft"), wrap: true));
        var frame = new BzFrame
        {
            Level = 1, State = disabled ? FrameState.Locked : selected ? FrameState.Current : FrameState.Normal,
            Padding = new Thickness(11, 7), Margin = new Thickness(4, 0), Content = col, Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand),
        };
        if (onClick is not null && !disabled) frame.PointerPressed += (_, _) => onClick();
        return frame;
    }

    /// <summary>Kit .tabs: switch the view of one panel. The selected tab has a rubric underline. <paramref name="items"/>, when given, gets each tab.</summary>
    public static Control Tabs(IEnumerable<(string Name, string? Count)> tabs, int selected, Action<int>? onPick = null, ICollection<Control>? items = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var i = 0;
        foreach (var (name, count) in tabs)
        {
            var on = i++ == selected;
            var t = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(CardUi.Text(name, 15, 20, CardUi.Res(on ? "Ink" : "InkSoft"), FontWeight.Bold, title: true));
            if (count is not null) t.Children.Add(CardUi.Text(count, 12, 16, CardUi.Res("InkSoft")));
            var tab = new Border { Height = 36, Padding = new Thickness(14, 0), BorderBrush = on ? CardUi.Res("Rubric") : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Child = t, Background = Brushes.Transparent };
            if (onPick is not null) { int index = i - 1; tab.Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand); tab.PointerPressed += (_, _) => onPick(index); }
            row.Children.Add(tab);
            items?.Add(tab);
        }
        return new Border { BorderBrush = CardUi.Res("Rule"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
    }

    /// <summary>Kit .seg: one of two or three values inline; the pressed one is an ink slab.</summary>
    public static Control Seg(IEnumerable<string> values, int selected, Action<int>? onPick = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var i = 0;
        foreach (var v in values)
        {
            var on = i == selected;
            var seg = new Border
            {
                Height = 30, Padding = new Thickness(12, 0), Background = on ? CardUi.Res("Ink") : Brushes.Transparent,
                BorderBrush = CardUi.Res("Rule"), BorderThickness = new Thickness(i == 0 ? 0 : 1, 0, 0, 0),
                Child = CardUi.Text(v, 14, 18, on ? CardUi.Res("Paper") : CardUi.Res("Ink"), FontWeight.Bold, title: true).WithCentered(),
            };
            if (onPick is not null) { int index = i; seg.Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand); seg.PointerPressed += (_, _) => onPick(index); }
            row.Children.Add(seg);
            i++;
        }
        return new Border { BorderBrush = CardUi.Res("Ink"), BorderThickness = new Thickness(1.5), HorizontalAlignment = HorizontalAlignment.Left, Child = row };
    }

    /// <summary>An attribute row: a Level 1 frame with a name, a minus button, the value and a plus button.</summary>
    /// <summary>A new hero's attribute: the name and a stepper without "was" columns, on one ruled row (a frame per row did not leave the name room, UI review L1).</summary>
    public static Control AttributeRow(string name, int value) => new Border
    {
        Padding = new Thickness(0, 4), BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, 1),
        Child = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8,
            Children = { CardUi.Text(name, 16, 22, null, FontWeight.Bold, title: true).With(t => t.VerticalAlignment = VerticalAlignment.Center), CardUi.Place(new BzStepper { Value = value, Minimum = 2, Maximum = 20, ShowsChange = false }, 1) },
        },
    };

    public static Control Panel(Control content, double width, FrameState state = FrameState.Normal) =>
        new BzFrame { Level = 2, State = state, Width = width, Padding = new Thickness(13, 13), Content = content, VerticalAlignment = VerticalAlignment.Stretch };

    public static Control Detail(string text) => CardUi.Text(text, 14, 19, CardUi.Res("InkSoft"), wrap: true);
}

/// <summary>New hero (kit screen "New hero"): four Level 2 steps (race, aura, class, attributes) and a Level 1 bar with the name and the one primary.
/// Mock content from the canvas; the real choices come from the rules when M5.2 wires it.</summary>
public sealed class BzNewHero : UserControl
{
    public BzNewHero()
    {
                Control Group(string caption, params Control[] choices) =>
            new StackPanel { Spacing = 4, Children = { CardUi.Caps(caption), new StackPanel { Spacing = 6, Children = { choices.Aggregate(new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 4 }, (g, c) => { g.Children.Add(CardUi.Place(c, g.Children.Count)); return g; }) } } } };

        var race = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Patterns.StepHeader(1, "Race", "Speed and one aura"),
                Group("Might + Agility · front line", Patterns.Choice("Human", "Speed 6"), Patterns.Choice("Sylvaren", "Speed 6")),
                Group("Agility + Mind · range and trickery", Patterns.Choice("Elf", "Speed 7", selected: true), Patterns.Choice("Gnome", "Speed 5")),
                Group("Mind + Might · durability", Patterns.Choice("Dwarf", "Speed 5"), Patterns.Choice("Drakin", "Speed 6")),
                Patterns.Detail("A race gives 1 attribute point (either attribute of its pair), speed and an aura. Any race can take any class."),
            },
        };
        var aura = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Patterns.StepHeader(2, "Aura", "Pick one, it cannot change"),
                Patterns.Choice("Keen Aim", sub: "+3 on Ranged and Area attacks for you and allies in range.", selected: true, chip: ("Ally aura", TagKind.AllyAura)),
                Patterns.Choice("Moonlit Veil", sub: "Enemies in range have −3 on Ranged and Area attacks.", chip: ("Enemy aura", TagKind.EnemyAura)),
                Patterns.Detail("Radius 3 now, 4 from level 4, 5 from level 10, 6 from level 20."),
            },
        };
        Control Power(string n, string d) => new StackPanel { Children = { CardUi.Text(n, 15, 19, null, FontWeight.Bold), CardUi.Text(d, 13, 17, CardUi.Res("InkSoft")) } };
        var cls = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Patterns.StepHeader(3, "Class", "Archetype sets pair and armor"),
                Patterns.Tabs([("Fighter", "heavy"), ("Rogue", "light"), ("Mage", "cloth")], 2),
                Patterns.Choice("Wizard", "Control", "Frail, attacks with Mind. Staff or tome, implement", selected: true),
                Patterns.Choice("Sorcerer", "Offense", "Frail, attacks with Mind. Innate power, a focus"),
                Patterns.Choice("Cleric", "Support", "Standard HP, attacks with Mind. Mace or holy symbol"),
                new StackPanel
                {
                    Spacing = 3,
                    Children =
                    {
                        CardUi.Caps("Wizard at level 1"),
                        Power("Force Dart", "Basic, at-will, ranged 10"), Power("Thunderclap", "At-will, Close blast 3, push 1"),
                        Power("Binding Mist", "Encounter, Area burst 1, immobilized"), Power("Spell Focus", "Passive, +2 attack on Close and Area"),
                    },
                },
            },
        };
        var attrs = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Patterns.StepHeader(4, "Attributes", "9 points at level 1"),
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Background = Brushes.Transparent, Children = { CardUi.Caps("Where the points go"), CardUi.Place(CardUi.Text("6 floor, 1 race, 2 class", 13, 17, CardUi.Res("InkSoft")), 1) } }
                            .With(g => ToolTip.SetTip(g, "Each attribute has a floor of 2. Free points arrive at 3 per level from level 2.")),
                        new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Elf point", 15, 30), CardUi.Place(Patterns.Seg(["Agility", "Mind"], 1), 1) } },
                        new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Class points", 15, 30), CardUi.Place(Patterns.Seg(["Mind +2", "Might +2"], 0), 1) } },
                    },
                },
                new StackPanel { Children = { Patterns.AttributeRow("Mind", 5), Patterns.AttributeRow("Might", 2), Patterns.AttributeRow("Agility", 2) } },
                new StackPanel
                {
                    Children =
                    {
                        CardUi.Caps("Starting numbers"),
                        Parts.Kv("Fortitude · from Might 2", "12"), Parts.Kv("Reflex · weak save", "12"), Parts.Kv("Will · from Mind 5", "15"),
                        Parts.Kv("Armor Class · cloth, tier 1", "10"), Parts.Kv("Attack · ranged, Mind 5 + staff 1", "+6"), Parts.Kv("Hit points · frail, 15% less", "13"),
                    },
                },
            },
        };

        var panels = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 16, Height = 636 };
        var col = 0;
        foreach (var p in new Control[] { race, aura, cls, attrs }) panels.Children.Add(CardUi.Place(Patterns.Panel(p, double.NaN), col++));

        var name = new StackPanel
        {
            Spacing = 2, Width = 300,
            Children =
            {
                CardUi.Caps("Name"),
                new Border { BorderBrush = CardUi.Res("Ink"), BorderThickness = new Thickness(0, 0, 0, 1.5), Child = CardUi.Text("Isolde", 20, 26, null, FontWeight.Bold, title: true) },
            },
        };
        var bar = new BzFrame
        {
            Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(18, 10),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 24,
                Children =
                {
                    name,
                    CardUi.Place(CardUi.Text("Elf Wizard · Keen Aim · 13 HP", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => t.VerticalAlignment = VerticalAlignment.Center), 1),
                    CardUi.Place(new BzButton { Content = "Recruit Isolde, Elf Wizard", Kind = ButtonKind.Primary }, 2),
                },
            },
        };
        Content = new StackPanel { Margin = new Thickness(20, 12), Spacing = 14, Children = { panels, bar } };
    }
}

/// <summary>Prologue level intro (kit screen "Prologue"): the road to town as five numbered levels, the story card and the rules notes.</summary>
public sealed class BzPrologue : UserControl
{
    public BzPrologue()
    {
        Control Stop(int n, string name, string voice, bool now)
        {
            var medal = new Grid
            {
                Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center,
                Children = { new BzMedallion { Diameter = 44 }, CardUi.Text(n.ToString(), 20, 24, null, FontWeight.Bold, title: true).WithCentered() },
            };
            return new StackPanel
            {
                Width = 170, Spacing = 4, Opacity = now ? 1 : 0.7,
                Children =
                {
                    medal,
                    CardUi.Text(name, 13, 15, null, now ? FontWeight.Bold : FontWeight.Normal).WithCentered(),
                    CardUi.Text(voice, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic).WithCentered(),
                },
            };
        }
        var track = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        var stops = new[] { ("The Cellar", "Alone"), ("The Old Well", "A second hero joins"), ("The Hollow Road", "A third hero joins"), ("The Gatehouse", "The party is complete"), ("The Gate", "Reach town") };
        for (var i = 0; i < stops.Length; i++)
        {
            if (i > 0) track.Children.Add(new Border { Width = 40, Height = 1.5, Background = CardUi.Res("InkFaint"), Margin = new Thickness(0, 22, 0, 0), VerticalAlignment = VerticalAlignment.Top });
            track.Children.Add(Stop(i + 1, stops[i].Item1, stops[i].Item2, i == 0));
        }
        var road = new BzFrame
        {
            Level = 2, Padding = new Thickness(15, 11),
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("The road to town", 23, 27, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text("The party grows from one hero to four", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic), 1) } },
                    track,
                },
            },
        };

        var story = new BzFrame
        {
            Level = 2, Padding = new Thickness(25, 22),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Caps("Level 1, The Cellar"), CardUi.Place(Parts.Stamp("Placeholder"), 1) } },
                    Parts.Title("You wake in the dark"),
                    Parts.Body("[Opening story text. Where the hero is, why, and what they are looking for. Not written yet.]"),
                    Parts.Rule(),
                    CardUi.Text("Rooms hold single weak creatures. At the end of the level a boss waits, with one action only.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
                },
            },
        };

        Control Note(string head, string line, string detail) => new BzFrame
        {
            Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(13, 9),
            Content = new StackPanel { Spacing = 2, Children = { CardUi.Text(head, 17, 21, null, FontWeight.Bold, title: true), CardUi.Text(line, 15, 20, wrap: true), CardUi.Text(detail, 13, 17, CardUi.Res("InkSoft"), wrap: true) } },
        };
        var hero = new BzFrame
        {
            Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 9),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12,
                Children =
                {
                    Parts.Portrait(52, "#a8801f"),
                    CardUi.Place(new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Children = { CardUi.Text("Brann, level 1", 17, 20, null, FontWeight.Bold, title: true), CardUi.Text("Human Duelist", 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic), CardUi.Text("17 HP · 2 attacks · 1 passive", 13, 17, CardUi.Res("InkSoft")) },
                    }, 1),
                },
            },
        };
        var right = new StackPanel
        {
            Width = 420, Spacing = 16,
            Children =
            {
                Note("No Wounds", "There is no town to cure them yet.", "Heroes can drop to 0 HP, but nothing is lost for it. Wounds start to matter from level 6."),
                Note("Surges heal fully", "At level 1, one surge is enough.", "Until level 4 a surge restores a hero completely. From level 4 a surge heals 25% of max HP, as in the rest of the game."),
                Note("Defeat is a free retry", "No loot lost, nothing to pay.", "If the party falls, the level starts again. HP is restored between levels. This only holds until the party reaches town."),
                hero,
                new BzButton { Content = "Begin level 1", Kind = ButtonKind.Primary, OnTable = true, HorizontalAlignment = HorizontalAlignment.Right },
            },
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        row.Children.Add(story);
        row.Children.Add(CardUi.Place(right, 1));
        Content = new StackPanel { Margin = new Thickness(20, 16), Spacing = 16, Children = { road, row } };
    }
}
